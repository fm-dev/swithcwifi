using WiFiSwitcher.Models;

namespace WiFiSwitcher.Services;

public static class ProfileAssignments
{
    public static Guid? ResolveInterface(AppSettings settings, IReadOnlyList<WiFiInterface> interfaces)
    {
        if (settings.SelectedInterfaceId is { } selected)
            return interfaces.Any(i => i.Id == selected) ? selected : null;
        return interfaces.Count == 1 ? interfaces[0].Id : null;
    }

    public static void Merge(AppSettings settings, IReadOnlyList<WiFiProfile> profiles,
        IReadOnlyList<WiFiInterface> interfaces)
    {
        // Resolve legacy identities only if exactly one physical adapter is present.
        if (interfaces.Count == 1)
        {
            foreach (var network in settings.Networks.Where(n => n.InterfaceId is null))
                if (!settings.Networks.Any(n => n.InterfaceId == interfaces[0].Id && n.ProfileName == network.ProfileName))
                    network.InterfaceId = interfaces[0].Id;
            foreach (var rule in settings.AutoSwitch.Rules.Where(r => r.TargetInterfaceId is null))
                if (profiles.Any(p => p.InterfaceId == interfaces[0].Id && p.ProfileName == rule.TargetProfileName))
                    rule.TargetInterfaceId = interfaces[0].Id;
        }
        foreach (var profile in profiles)
        {
            if (!settings.Networks.Any(n => Matches(n, profile)))
                settings.Networks.Add(new NetworkAssignment
                {
                    InterfaceId = profile.InterfaceId, ProfileName = profile.ProfileName,
                    DisplayName = profile.ProfileName
                });
        }
    }

    public static bool Matches(NetworkAssignment assignment, WiFiProfile profile) =>
        assignment.InterfaceId == profile.InterfaceId &&
        string.Equals(assignment.ProfileName, profile.ProfileName, StringComparison.Ordinal);

    public static List<NetworkAssignment> Eligible(AppSettings settings,
        IReadOnlyList<WiFiProfile> profiles, Guid interfaceId) =>
        settings.Networks.Where(n => n.Enabled && n.Number > 0 && n.InterfaceId == interfaceId &&
            profiles.Any(p => Matches(n, p))).OrderBy(n => n.Number).ToList();

    public static int NextNumber(IEnumerable<NetworkAssignment> networks)
    {
        var used = networks.Where(n => n.Enabled && n.Number.HasValue).Select(n => n.Number!.Value).ToHashSet();
        var number = 1;
        while (used.Contains(number)) number++;
        return number;
    }

    public static NetworkAssignment? Next(IReadOnlyList<NetworkAssignment> eligible, ConnectionStatus current)
    {
        if (eligible.Count == 0) return null;
        var index = -1;
        if (current.State == ConnectionState.Connected)
            for (var i = 0; i < eligible.Count; i++)
                if (eligible[i].InterfaceId == current.InterfaceId && eligible[i].ProfileName == current.ActiveProfileName)
                    index = i;
        return eligible[(index + 1) % eligible.Count];
    }
}
