namespace WiFiSwitcher.Models;

public sealed record NetworkAssignment
{
    public Guid? InterfaceId { get; set; }
    public string ProfileName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public int? Number { get; set; }
    public bool Enabled { get; set; }
}
