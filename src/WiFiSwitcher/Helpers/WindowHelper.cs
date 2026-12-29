using System.Runtime.InteropServices;
using WiFiSwitcher.Models;

namespace WiFiSwitcher.Helpers;

public static class WindowHelper
{
    public static Point VisiblePosition(WidgetPosition? position, Size size)
    {
        var proposed = position is null
            ? new Point(Screen.PrimaryScreen!.WorkingArea.Right - size.Width - 24, Screen.PrimaryScreen.WorkingArea.Top + 24)
            : new Point(position.X, position.Y);
        var area = Screen.FromRectangle(new Rectangle(proposed, size)).WorkingArea;
        return new Point(Math.Clamp(proposed.X, area.Left, Math.Max(area.Left, area.Right - size.Width)),
            Math.Clamp(proposed.Y, area.Top, Math.Max(area.Top, area.Bottom - size.Height)));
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
