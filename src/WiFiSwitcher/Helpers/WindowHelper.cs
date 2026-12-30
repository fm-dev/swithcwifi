using System.Runtime.InteropServices;
using WiFiSwitcher.Models;

namespace WiFiSwitcher.Helpers;

public static class WindowHelper
{
    public static Point NotchPosition(Rectangle workingArea, Size size) =>
        new(workingArea.Left + Math.Max(0, (workingArea.Width - size.Width) / 2), workingArea.Top);

    public static Point ClampPosition(Rectangle area, Size size, Point position) =>
        new(Math.Clamp(position.X, area.Left, Math.Max(area.Left, area.Right - size.Width)),
            Math.Clamp(position.Y, area.Top, Math.Max(area.Top, area.Bottom - size.Height)));

    public static Point FloatingPosition(Rectangle area, Size size, int compactWidth, WidgetPosition? position) =>
        ClampPosition(area, size, position is null ? NotchPosition(area, size) :
            new Point(position.X + (compactWidth - size.Width) / 2, position.Y));

    public static WidgetPosition DockPosition(Rectangle area, Size compactSize, HorizontalAlignment alignment, int margin)
    {
        var x = alignment switch
        {
            HorizontalAlignment.Left => area.Left + margin,
            HorizontalAlignment.Right => area.Right - compactSize.Width - margin,
            _ => area.Left + (area.Width - compactSize.Width) / 2
        };
        var y = alignment == HorizontalAlignment.Center ? area.Top + margin : area.Top + (area.Height - compactSize.Height) / 2;
        var point = ClampPosition(area, compactSize, new Point(x, y));
        return new(point.X, point.Y);
    }

    public static Point VisiblePosition(WidgetPosition? position, Size size)
    {
        var proposed = position is null
            ? new Point(Screen.PrimaryScreen!.WorkingArea.Right - size.Width - 24, Screen.PrimaryScreen.WorkingArea.Top + 24)
            : new Point(position.X, position.Y);
        var area = Screen.FromRectangle(new Rectangle(proposed, size)).WorkingArea;
        return ClampPosition(area, size, proposed);
    }

    public static void Drag(Form form)
    {
        ReleaseCapture();
        SendMessage(form.Handle, 0x00A1, new IntPtr(2), IntPtr.Zero);
    }

    public static void ActivateDialog(Form owner)
    {
        if (owner.WindowState == FormWindowState.Minimized) owner.WindowState = FormWindowState.Normal;
        // A disabled owner cannot receive input; bring its active modal popup forward.
        SetForegroundWindow(GetLastActivePopup(owner.Handle));
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetLastActivePopup(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
}
