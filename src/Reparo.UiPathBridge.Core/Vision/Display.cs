using System.Runtime.InteropServices;
using static Reparo.UiPathBridge.Core.Vision.NativeMethods;

namespace Reparo.UiPathBridge.Core.Vision;

/// <summary>A monitor as Windows places it on the virtual desktop, in physical pixels.</summary>
internal sealed record Display(string Device, int Left, int Top, int Width, int Height)
{
    public static int Count => GetSystemMetrics(MonitorCount);

    public static Display OfForegroundWindow()
    {
        var window = GetForegroundWindow();
        var monitor = window == IntPtr.Zero ? MonitorFromPoint(default, MonitorDefaultToPrimary) : MonitorFromWindow(window, MonitorDefaultToPrimary);
        return Of(monitor)!;
    }

    public static Display? Named(string device)
    {
        Display? found = null;
        _ = EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr monitor, IntPtr _, ref Rect _, IntPtr _) =>
        {
            found = Of(monitor) is { } display && display.Device == device ? display : found;
            return true;
        }, IntPtr.Zero);
        return found;
    }

    private static Display? Of(IntPtr monitor)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info))
        {
            return null;
        }

        var area = info.Monitor;
        return new(info.Device, area.Left, area.Top, area.Right - area.Left, area.Bottom - area.Top);
    }
}
