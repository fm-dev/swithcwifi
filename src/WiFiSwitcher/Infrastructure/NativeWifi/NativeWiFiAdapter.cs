using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using WiFiSwitcher.Interfaces;
using WiFiSwitcher.Models;

namespace WiFiSwitcher.Infrastructure.NativeWifi;

public sealed class NativeWiFiAdapter : IWiFiAdapter
{
    private static WlanClientHandle Open()
    {
        var result = WlanApi.WlanOpenHandle(2, IntPtr.Zero, out _, out var handle);
        if (result == 0) return handle;
        handle?.Dispose();
        Check(result, "Membuka layanan WiFi");
        throw new InvalidOperationException();
    }

    private static void Check(uint result, string action)
    {
        if (result == 0) return;
        var reason = result switch
        {
            5 => "Akses ditolak. Periksa izin lokasi Windows untuk aplikasi desktop dan kebijakan jaringan organisasi.",
            1062 => "Layanan WLAN AutoConfig tidak aktif. Aktifkan melalui Windows Services.",
            50 => "Adapter tidak mendukung operasi ini.",
            1168 => "Adapter atau profil tidak ditemukan. Muat ulang profil di Pengaturan.",
            5023 => "WiFi belum siap. Periksa mode pesawat dan kondisi adapter.",
            _ => new Win32Exception(unchecked((int)result)).Message
        };
        throw new InvalidOperationException($"{action}: {reason} (Windows {result})");
    }

    private static List<T> ReadList<T>(IntPtr list) where T : struct
    {
        var count = Marshal.ReadInt32(list);
        if (count is < 0 or > 10000) throw new InvalidOperationException("Daftar WLAN tidak valid.");
        var size = Marshal.SizeOf<T>();
        var items = new List<T>(count);
        // Native WLAN lists start with DWORD count and DWORD currentIndex.
        for (var i = 0; i < count; i++)
            items.Add(Marshal.PtrToStructure<T>(IntPtr.Add(list, 8 + i * size)));
        return items;
    }

    private static List<WlanApi.InterfaceInfo> Enumerate(WlanClientHandle handle)
    {
        IntPtr list = IntPtr.Zero;
        try
        {
            Check(WlanApi.WlanEnumInterfaces(handle, IntPtr.Zero, out list), "Membaca adapter");
            return ReadList<WlanApi.InterfaceInfo>(list);
        }
        finally { if (list != IntPtr.Zero) WlanApi.WlanFreeMemory(list); }
    }

    public Task<IReadOnlyList<WiFiInterface>> GetInterfacesAsync(CancellationToken ct) => Task.Run<IReadOnlyList<WiFiInterface>>(() =>
    {
        ct.ThrowIfCancellationRequested();
        using var handle = Open();
        return Enumerate(handle).Select(i => new WiFiInterface(i.Id, i.Description)).ToList();
    }, ct);

    public Task<IReadOnlyList<WiFiProfile>> GetProfilesAsync(CancellationToken ct) => Task.Run<IReadOnlyList<WiFiProfile>>(() =>
    {
        using var handle = Open();
        var profiles = new List<WiFiProfile>();
        foreach (var adapter in Enumerate(handle))
        {
            ct.ThrowIfCancellationRequested();
            IntPtr list = IntPtr.Zero;
            try
            {
                Check(WlanApi.WlanGetProfileList(handle, in adapter.Id, IntPtr.Zero, out list), "Membaca profil tersimpan");
                profiles.AddRange(ReadList<WlanApi.ProfileInfo>(list).Select(p => new WiFiProfile(adapter.Id, p.Name)));
            }
            finally { if (list != IntPtr.Zero) WlanApi.WlanFreeMemory(list); }
        }
        return profiles;
    }, ct);

    public Task<ConnectionStatus> GetConnectionStatusAsync(Guid interfaceId, CancellationToken ct) => Task.Run(() =>
    {
        ct.ThrowIfCancellationRequested();
        using var handle = Open();
        IntPtr data = IntPtr.Zero;
        try
        {
            var result = WlanApi.WlanQueryInterface(handle, in interfaceId, 7, IntPtr.Zero, out var size, out data, out _);
            if (result == 5023) return new ConnectionStatus(interfaceId, ConnectionState.Disconnected);
            Check(result, "Membaca status koneksi");
            if (size < Marshal.SizeOf<WlanApi.ConnectionAttributes>())
                throw new InvalidOperationException("Data koneksi WLAN tidak lengkap.");
            var value = Marshal.PtrToStructure<WlanApi.ConnectionAttributes>(data);
            var state = value.State switch
            {
                1 or 2 => ConnectionState.Connected,
                5 or 6 or 7 => ConnectionState.Connecting,
                4 => ConnectionState.Disconnected,
                _ => ConnectionState.Unknown
            };
            if (state != ConnectionState.Connected) return new ConnectionStatus(interfaceId, state);
            var ssid = value.Association.Ssid;
            if (ssid.Length > 32) throw new InvalidOperationException("SSID WLAN tidak valid.");
            string name;
            try { name = new UTF8Encoding(false, true).GetString(ssid.Bytes, 0, (int)ssid.Length); }
            catch (DecoderFallbackException) { name = "0x" + Convert.ToHexString(ssid.Bytes.AsSpan(0, (int)ssid.Length)); }
            return new ConnectionStatus(interfaceId, state, value.ProfileName, name);
        }
        finally { if (data != IntPtr.Zero) WlanApi.WlanFreeMemory(data); }
    }, ct);

    public Task RequestConnectionAsync(WiFiProfile profile, CancellationToken ct) => Task.Run(() =>
    {
        ct.ThrowIfCancellationRequested();
        if (profile.InterfaceId == Guid.Empty || string.IsNullOrWhiteSpace(profile.ProfileName) ||
            profile.ProfileName.Length > 255 || profile.ProfileName.Contains('\0'))
            throw new ArgumentException("Identitas profil tidak valid.");
        using var handle = Open();
        var parameters = new WlanApi.ConnectionParameters { Mode = 0, Profile = profile.ProfileName, BssType = 3 };
        Check(WlanApi.WlanConnect(handle, profile.InterfaceId, in parameters, IntPtr.Zero), "Meminta koneksi WiFi");
    }, ct);
}
