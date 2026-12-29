using WiFiSwitcher.Models;

namespace WiFiSwitcher.Controls;

public sealed class NetworkButton : Button
{
    public NetworkAssignment Assignment { get; }

    public NetworkButton(NetworkAssignment assignment)
    {
        Assignment = assignment;
        var label = string.IsNullOrWhiteSpace(assignment.DisplayName) ? assignment.ProfileName : assignment.DisplayName;
        Text = $"{assignment.Number}: {label}";
        AccessibleName = $"Hubungkan nomor {assignment.Number}, {label}";
        AutoEllipsis = true;
        Size = new Size(180, 42);
        Margin = new Padding(0, 0, 8, 8);
        FlatStyle = FlatStyle.Flat;
        Cursor = Cursors.Hand;
        UseVisualStyleBackColor = false;
        SetActive(false);
    }

    public void SetActive(bool active)
    {
        BackColor = active ? Color.FromArgb(28, 66, 61) : Theme.Surface;
        ForeColor = active ? Theme.Accent : Theme.Text;
        FlatAppearance.BorderColor = active ? Theme.Accent : Theme.Border;
        FlatAppearance.BorderSize = active ? 2 : 1;
        AccessibleDescription = active ? "Profil terhubung, dikonfirmasi Windows" : "Hubungkan profil tersimpan";
    }
}
