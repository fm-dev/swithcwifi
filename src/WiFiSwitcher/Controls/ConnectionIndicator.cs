using WiFiSwitcher.Models;

namespace WiFiSwitcher.Controls;

public sealed class ConnectionIndicator : Label
{
    public ConnectionIndicator()
    {
        AutoSize = false;
        AutoEllipsis = true;
        Height = 29;
        TextAlign = ContentAlignment.MiddleLeft;
        SetStatus(new(null, ConnectionState.Unknown));
    }

    public void SetStatus(ConnectionStatus status)
    {
        var actual = string.IsNullOrEmpty(status.ActiveSsid) ? status.ActiveProfileName : status.ActiveSsid;
        (Text, ForeColor) = status.State switch
        {
            ConnectionState.Connected => ($"●  {actual}", CapsuleDrawing.Accent),
            ConnectionState.Connecting => ($"●  Menghubungkan: {status.RequestedProfileName ?? "WiFi"}…", Theme.Amber),
            ConnectionState.Disconnected => ("○  WiFi terputus", Theme.Muted),
            ConnectionState.Failed => ($"!  Gagal — {(actual is null ? "koneksi belum dikonfirmasi" : $"aktual: {actual}")}", Theme.Red),
            _ => ("○  Status belum diketahui", Theme.Muted)
        };
        AccessibleName = status.State == ConnectionState.Connected ? $"Terhubung: {actual}" : Text;
    }
}
