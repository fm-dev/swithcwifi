namespace WiFiSwitcher.Controls;

internal static class Theme
{
    internal static readonly Color Background = Color.FromArgb(20, 24, 33);
    internal static readonly Color Surface = Color.FromArgb(31, 38, 50);
    internal static readonly Color Border = Color.FromArgb(56, 66, 83);
    internal static readonly Color Text = Color.FromArgb(233, 239, 247);
    internal static readonly Color Muted = Color.FromArgb(163, 175, 194);
    internal static readonly Color Accent = Color.FromArgb(104, 221, 183);
    internal static readonly Color Amber = Color.FromArgb(255, 199, 103);
    internal static readonly Color Red = Color.FromArgb(255, 136, 143);

    internal static Button Button(string text, int width = 100)
    {
        var button = new Button
        {
            Text = text, Width = width, Height = 34, FlatStyle = FlatStyle.Flat,
            BackColor = Surface, ForeColor = Text, Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 8, 8), UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderColor = Border;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(44, 55, 70);
        return button;
    }

    internal static Label Label(string text, bool secondary = false) => new()
    {
        Text = text, AutoSize = true, ForeColor = secondary ? Muted : Text,
        Margin = new Padding(0, 4, 12, 4)
    };
}
