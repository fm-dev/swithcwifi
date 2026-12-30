using System.Drawing.Drawing2D;

namespace WiFiSwitcher.Controls;

internal static class CapsuleDrawing
{
    internal static readonly Color Background = Color.FromArgb(11, 18, 22);
    internal static readonly Color Surface = Color.FromArgb(22, 30, 35);
    internal static readonly Color Border = Color.FromArgb(42, 56, 64);
    internal static readonly Color Accent = Color.FromArgb(120, 232, 197);

    internal static GraphicsPath Round(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        var diameter = Math.Max(1, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    internal static void Signal(Graphics graphics, RectangleF bounds, Color color, bool connected)
    {
        var unit = bounds.Width / 20f;
        using var pen = new Pen(color, 1.6f * unit) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        graphics.DrawArc(pen, bounds.X, bounds.Y, bounds.Width, bounds.Height, 220, 100);
        graphics.DrawArc(pen, bounds.X + 4 * unit, bounds.Y + 4 * unit, 12 * unit, 10 * unit, 220, 100);
        using var brush = new SolidBrush(color);
        graphics.FillEllipse(brush, bounds.X + 8.5f * unit, bounds.Y + 10 * unit, 3 * unit, 3 * unit);
        if (!connected) graphics.DrawLine(pen, bounds.X + unit, bounds.Y - unit, bounds.Right - unit, bounds.Bottom);
    }

    internal static Color Blend(Color from, Color to, double amount) => Color.FromArgb(
        (int)(from.R + (to.R - from.R) * amount), (int)(from.G + (to.G - from.G) * amount),
        (int)(from.B + (to.B - from.B) * amount));
}

internal sealed class NotchHeader : Button
{
    internal Color StatusColor { get; set; } = Theme.Muted;
    internal string ConnectionLabel { get; set; } = "Terputus";
    internal bool Connected { get; set; }
    internal bool Vertical { get; set; }
    internal HorizontalAlignment Alignment { get; set; } = HorizontalAlignment.Center;

    internal bool IsTogglePoint(Point point) => Vertical
        ? point.Y >= Height - (int)Math.Round(32 * DeviceDpi / 96f)
        : point.X >= Width - (int)Math.Round(28 * DeviceDpi / 96f);

    internal NotchHeader()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Name = "NotchToggle";
        Text = "WiFi Switcher";
        AccessibleName = "Buka atau ringkas panel WiFi";
        Cursor = Cursors.Hand;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = CapsuleDrawing.Background;
        ForeColor = Theme.Text;
        Margin = Padding.Empty;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var scale = DeviceDpi / 96f;
        e.Graphics.Clear(BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (Vertical)
        {
            PaintVertical(e.Graphics, scale);
            return;
        }
        var center = Height / 2f;
        CapsuleDrawing.Signal(e.Graphics, new RectangleF(10 * scale, center - 6 * scale, 17 * scale, 14 * scale), StatusColor, Connected);
        using var dot = new SolidBrush(StatusColor);
        e.Graphics.FillEllipse(dot, Width - 115 * scale, center - 2 * scale, 4 * scale, 4 * scale);
        TextRenderer.DrawText(e.Graphics, Text, Font,
            new Rectangle((int)(34 * scale), 0, Math.Max(0, Width - (int)(155 * scale)), Height), ForeColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        using var statusFont = new Font(Font.FontFamily, 7.5f);
        TextRenderer.DrawText(e.Graphics, ConnectionLabel, statusFont,
            new Rectangle(Width - (int)(106 * scale), 0, (int)(82 * scale), Height), StatusColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        var arrowX = Width - 14 * scale;
        using var arrow = new Pen(Theme.Muted, 1.4f * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        e.Graphics.DrawLines(arrow, new PointF[] { new(arrowX - 3 * scale, center - 1.5f * scale),
            new(arrowX, center + 1.5f * scale), new(arrowX + 3 * scale, center - 1.5f * scale) });
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -8, -6), ForeColor, BackColor);
    }

    private void PaintVertical(Graphics graphics, float scale)
    {
        var center = Width / 2f;
        CapsuleDrawing.Signal(graphics, new RectangleF(center - 10 * scale, 17 * scale, 20 * scale, 17 * scale), StatusColor, Connected);
        TextRenderer.DrawText(graphics, Text.Replace("-", "-\n"), Font,
            new Rectangle((int)(6 * scale), (int)(46 * scale), Width - (int)(12 * scale), Height - (int)(120 * scale)), ForeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        using var dot = new SolidBrush(StatusColor);
        graphics.FillEllipse(dot, center - 2 * scale, Height - 65 * scale, 4 * scale, 4 * scale);
        using var statusFont = new Font(Font.FontFamily, 7.5f);
        TextRenderer.DrawText(graphics, ConnectionLabel, statusFont,
            new Rectangle((int)(3 * scale), Height - (int)(55 * scale), Width - (int)(6 * scale), (int)(20 * scale)), StatusColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        var direction = Alignment == HorizontalAlignment.Left ? 1 : -1;
        var arrowY = Height - 19 * scale;
        using var arrow = new Pen(Theme.Muted, 1.4f * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        graphics.DrawLines(arrow, new PointF[] { new(center - direction * 2 * scale, arrowY - 4 * scale),
            new(center + direction * 2 * scale, arrowY), new(center - direction * 2 * scale, arrowY + 4 * scale) });
        if (Focused && ShowFocusCues)
        {
            using var focus = CapsuleDrawing.Round(Rectangle.Inflate(ClientRectangle, -4, -4), 28 * scale);
            using var outline = new Pen(Theme.Muted, scale);
            graphics.DrawPath(outline, focus);
        }
    }
}

public class CapsuleButton : Button
{
    private bool hovered;
    private bool pressed;
    public int CornerRadius { get; set; } = 9;

    public CapsuleButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        FlatStyle = FlatStyle.Flat;
        UseVisualStyleBackColor = false;
        AutoEllipsis = true;
        BackColor = CapsuleDrawing.Surface;
        ForeColor = Theme.Text;
        FlatAppearance.BorderColor = CapsuleDrawing.Border;
        Size = new Size(100, 32);
        Margin = new Padding(0, 0, 8, 4);
        Cursor = Cursors.Hand;
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width < 2 || Height < 2) return;
        using var path = CapsuleDrawing.Round(ClientRectangle, CornerRadius * DeviceDpi / 96f);
        var old = Region;
        Region = new Region(path);
        old?.Dispose();
    }

    protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hovered = pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { pressed = e.Button == MouseButtons.Left; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var fill = Enabled ? BackColor : CapsuleDrawing.Surface;
        if (Enabled && hovered) fill = CapsuleDrawing.Blend(fill, pressed ? Color.Black : Color.White, pressed ? 0.16 : 0.09);
        var border = Enabled ? FlatAppearance.BorderColor : CapsuleDrawing.Border;
        var bounds = new RectangleF(0.75f, 0.75f, Width - 1.5f, Height - 1.5f);
        using var path = CapsuleDrawing.Round(bounds, CornerRadius * DeviceDpi / 96f);
        using var brush = new SolidBrush(fill);
        using var pen = new Pen(border, Math.Max(1, FlatAppearance.BorderSize * DeviceDpi / 96f));
        e.Graphics.FillPath(brush, path);
        e.Graphics.DrawPath(pen, path);
        PaintContent(e.Graphics, Enabled ? ForeColor : Theme.Muted);
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -6, -6), ForeColor, fill);
    }

    protected virtual void PaintContent(Graphics graphics, Color textColor)
    {
        var padding = Width < 48 * DeviceDpi / 96f ? 4 : 8;
        var textBounds = Rectangle.Inflate(ClientRectangle, -(int)Math.Round(padding * DeviceDpi / 96f), 0);
        TextRenderer.DrawText(graphics, Text, Font, textBounds, textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

internal sealed class CapsuleToggle : CheckBox
{
    internal CapsuleToggle()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
        AutoSize = false;
        BackColor = CapsuleDrawing.Background;
        Size = new Size(42, 22);
        Margin = new Padding(0, 0, 8, 4);
        Cursor = Cursors.Hand;
        AccessibleName = "Auto Switch";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var scale = DeviceDpi / 96f;
        e.Graphics.Clear(BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var track = new RectangleF((Width - 34 * scale) / 2, (Height - 18 * scale) / 2, 34 * scale, 18 * scale);
        using var path = CapsuleDrawing.Round(track, 9 * scale);
        using var brush = new SolidBrush(Checked && Enabled ? CapsuleDrawing.Accent : CapsuleDrawing.Border);
        e.Graphics.FillPath(brush, path);
        using var thumb = new SolidBrush(Checked && Enabled ? CapsuleDrawing.Background : Theme.Text);
        e.Graphics.FillEllipse(thumb, track.X + (Checked ? 18 : 2) * scale, track.Y + 2 * scale, 14 * scale, 14 * scale);
        if (Focused && ShowFocusCues)
        {
            using var focus = CapsuleDrawing.Round(RectangleF.Inflate(track, scale, scale), 10 * scale);
            using var outline = new Pen(Theme.Text, scale);
            e.Graphics.DrawPath(outline, focus);
        }
    }
}

internal sealed class WiFiSymbol : Control
{
    internal bool Connected { get; set; }

    internal WiFiSymbol()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        BackColor = CapsuleDrawing.Background;
        TabStop = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var scale = DeviceDpi / 96f;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var size = Math.Min(Width, Height);
        using var path = CapsuleDrawing.Round(new RectangleF(0, (Height - size) / 2f, size, size), 10 * scale);
        using var fill = new SolidBrush(Connected ? Color.FromArgb(21, 57, 46) : CapsuleDrawing.Surface);
        e.Graphics.FillPath(fill, path);
        CapsuleDrawing.Signal(e.Graphics, new RectangleF((size - 18 * scale) / 2f, (Height - 14 * scale) / 2f,
            18 * scale, 15 * scale), Connected ? CapsuleDrawing.Accent : Theme.Muted, Connected);
    }
}

internal sealed class EmptyNetworkPanel : Control
{
    internal EmptyNetworkPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        BackColor = CapsuleDrawing.Background;
        Name = "EmptyNetworksMessage";
        Text = "Belum ada profil WiFi";
        AccessibleName = Text;
        AccessibleRole = AccessibleRole.StaticText;
        Dock = DockStyle.Fill;
        TabStop = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var scale = DeviceDpi / 96f;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = CapsuleDrawing.Round(ClientRectangle, 12 * scale);
        using var fill = new SolidBrush(CapsuleDrawing.Surface);
        e.Graphics.FillPath(fill, path);
        CapsuleDrawing.Signal(e.Graphics, new RectangleF(Width / 2f - 10 * scale, 14 * scale, 20 * scale, 17 * scale), Theme.Muted, false);
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(0, (int)(40 * scale), Width, (int)(24 * scale)), Theme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        using var hint = new Font(Font.FontFamily, 7.5f);
        TextRenderer.DrawText(e.Graphics, "Tambahkan jaringan melalui pengaturan.", hint,
            new Rectangle(0, (int)(65 * scale), Width, (int)(22 * scale)), Theme.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}
