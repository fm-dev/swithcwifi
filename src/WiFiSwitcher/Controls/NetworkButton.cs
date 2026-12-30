using WiFiSwitcher.Models;

using System.Drawing.Drawing2D;

namespace WiFiSwitcher.Controls;

public sealed class NetworkButton : CapsuleButton
{
    public NetworkAssignment Assignment { get; }
    public bool IsActive { get; private set; }
    public bool IsSelected { get; private set; }

    public NetworkButton(NetworkAssignment assignment)
    {
        Assignment = assignment;
        var label = string.IsNullOrWhiteSpace(assignment.DisplayName) ? assignment.ProfileName : assignment.DisplayName;
        Text = $"{assignment.Number}: {label}";
        AccessibleName = $"Pilih profil {assignment.Number}, {label}";
        AutoEllipsis = true;
        CornerRadius = 12;
        Size = new Size(128, 80);
        Margin = new Padding(0, 0, 8, 8);
        FlatStyle = FlatStyle.Flat;
        Cursor = Cursors.Hand;
        UseVisualStyleBackColor = false;
        SetState(false, false);
    }

    public void SetState(bool active, bool selected)
    {
        IsActive = active;
        IsSelected = selected;
        BackColor = selected ? Color.FromArgb(35, 69, 60) : active ? Color.FromArgb(21, 57, 46) : CapsuleDrawing.Surface;
        ForeColor = Theme.Text;
        FlatAppearance.BorderColor = selected ? CapsuleDrawing.Accent : active ? Color.FromArgb(43, 97, 78) : CapsuleDrawing.Border;
        FlatAppearance.BorderSize = 1;
        AccessibleDescription = active ? "Terhubung, dikonfirmasi Windows" : selected ? "Dipilih; tekan Alihkan untuk menghubungkan" : "Siap dialihkan";
        Invalidate();
    }

    protected override void PaintContent(Graphics graphics, Color textColor)
    {
        var scale = DeviceDpi / 96f;
        var accent = CapsuleDrawing.Accent;
        var badge = new RectangleF(10 * scale, 10 * scale, 21 * scale, 21 * scale);
        using var badgeFill = new SolidBrush(IsSelected && Enabled ? accent : Color.FromArgb(30, 43, 49));
        graphics.FillEllipse(badgeFill, badge);
        using var caption = new Font(Font.FontFamily, 7.5f);
        TextRenderer.DrawText(graphics, Assignment.Number.ToString(), caption, Rectangle.Round(badge),
            IsSelected && Enabled ? CapsuleDrawing.Background : Theme.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        using var status = new SolidBrush(Enabled ? accent : Theme.Muted);
        if (IsSelected)
        {
            using var check = new Pen(Enabled ? accent : Theme.Muted, 1.5f * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            graphics.DrawLines(check, new PointF[] { new(Width - 22 * scale, 19 * scale), new(Width - 19 * scale, 22 * scale), new(Width - 14 * scale, 16 * scale) });
        }
        else if (IsActive) graphics.FillEllipse(status, Width - 17 * scale, 16 * scale, 4 * scale, 4 * scale);
        var label = string.IsNullOrWhiteSpace(Assignment.DisplayName) ? Assignment.ProfileName : Assignment.DisplayName;
        using var labelFont = new Font(Font, FontStyle.Bold);
        TextRenderer.DrawText(graphics, label, labelFont,
            new Rectangle((int)(9 * scale), (int)(40 * scale), Width - (int)(18 * scale), (int)(20 * scale)), textColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(graphics, IsActive ? "Terhubung" : IsSelected ? "Dipilih" : "Siap dialihkan", caption,
            new Rectangle((int)(9 * scale), (int)(60 * scale), Width - (int)(18 * scale), (int)(16 * scale)),
            IsActive || IsSelected ? accent : Theme.Muted,
            TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}
