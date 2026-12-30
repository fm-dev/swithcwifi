using System.Runtime.InteropServices;

namespace WiFiSwitcher.Controls;

internal static class Theme
{
    internal static bool LightMode { get; set; }
    internal static Color Background => LightMode ? Color.FromArgb(245, 248, 250) : Color.FromArgb(20, 24, 33);
    internal static Color Surface => LightMode ? Color.White : Color.FromArgb(31, 38, 50);
    internal static Color Border => LightMode ? Color.FromArgb(199, 211, 216) : Color.FromArgb(56, 66, 83);
    internal static Color Text => LightMode ? Color.FromArgb(23, 43, 48) : Color.FromArgb(233, 239, 247);
    internal static Color Muted => LightMode ? Color.FromArgb(85, 105, 115) : Color.FromArgb(163, 175, 194);
    internal static Color Accent => LightMode ? Color.FromArgb(10, 116, 89) : Color.FromArgb(104, 221, 183);
    internal static Color Amber => LightMode ? Color.FromArgb(139, 85, 0) : Color.FromArgb(255, 199, 103);
    internal static Color Red => LightMode ? Color.FromArgb(181, 39, 56) : Color.FromArgb(255, 136, 143);
    internal static Color Selection => LightMode ? Color.FromArgb(211, 234, 229) : Color.FromArgb(49, 65, 82);

    internal static void Apply(Control control, bool widget = false)
    {
        control.BackColor = widget ? CapsuleDrawing.Background : Background;
        control.ForeColor = control.Tag as string == "Secondary" ? Muted : Text;
        switch (control)
        {
            case NetworkButton network:
                network.SetState(network.IsActive, network.IsSelected);
                break;
            case Button button when button is not NotchHeader:
                button.BackColor = widget ? CapsuleDrawing.Surface : Surface;
                button.FlatAppearance.BorderColor = widget ? CapsuleDrawing.Border : Border;
                button.FlatAppearance.MouseOverBackColor = Selection;
                break;
            case DataGridView grid:
                grid.BackgroundColor = Surface;
                grid.GridColor = Border;
                grid.ColumnHeadersDefaultCellStyle.BackColor = Surface;
                grid.ColumnHeadersDefaultCellStyle.ForeColor = Muted;
                grid.DefaultCellStyle.BackColor = Background;
                grid.DefaultCellStyle.ForeColor = Text;
                grid.DefaultCellStyle.SelectionBackColor = Selection;
                grid.DefaultCellStyle.SelectionForeColor = Text;
                break;
            case ComboBox or NumericUpDown or TextBox or ListBox:
                control.BackColor = Surface;
                break;
        }
        foreach (Control child in control.Controls) Apply(child, widget);
        if (control.ContextMenuStrip is { } menu)
        {
            menu.ForeColor = Text;
            menu.BackColor = Surface;
            menu.Renderer = new MenuRenderer();
        }
        if (control is Form form && form.IsHandleCreated)
        {
            var dark = LightMode ? 0 : 1;
            DwmSetWindowAttribute(form.Handle, 20, ref dark, sizeof(int));
        }
        control.Invalidate();
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    private sealed class MenuRenderer() : ToolStripProfessionalRenderer(new MenuColors())
    {
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = Text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Muted;
            base.OnRenderArrow(e);
        }
    }

    private sealed class MenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Surface;
        public override Color ImageMarginGradientBegin => Surface;
        public override Color ImageMarginGradientMiddle => Surface;
        public override Color ImageMarginGradientEnd => Surface;
        public override Color MenuBorder => Border;
        public override Color MenuItemBorder => Border;
        public override Color MenuItemSelected => Selection;
        public override Color MenuItemSelectedGradientBegin => Selection;
        public override Color MenuItemSelectedGradientEnd => Selection;
        public override Color CheckBackground => Selection;
        public override Color CheckSelectedBackground => Selection;
        public override Color SeparatorDark => Border;
        public override Color SeparatorLight => Surface;
    }

    internal static Button Button(string text, int width = 100)
    {
        var button = new Button
        {
            Text = text, Width = width, Height = 34, FlatStyle = FlatStyle.Flat,
            BackColor = Surface, ForeColor = Text, Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 8, 8), UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderColor = Border;
        button.FlatAppearance.MouseOverBackColor = Selection;
        return button;
    }

    internal static Label Label(string text, bool secondary = false) => new()
    {
        Text = text, AutoSize = true, ForeColor = secondary ? Muted : Text, Tag = secondary ? "Secondary" : null,
        Margin = new Padding(0, 4, 12, 4)
    };
}
