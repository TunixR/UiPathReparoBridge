using System.Diagnostics;
using Reparo.UiPathBridge.Core.Vision;

namespace Reparo.UiPathBridge.Core;

/// <summary>The application an Event in the UI log names: the title of the window in the foreground, else the name of its process.</summary>
public delegate string? ForegroundApplication();

public static class ForegroundWindow
{
    private const int TitleLimit = 512;

    public static string? Application()
    {
        var window = NativeMethods.GetForegroundWindow();
        if (window == IntPtr.Zero)
        {
            return null;
        }

        var title = new char[TitleLimit];
        var length = NativeMethods.GetWindowText(window, title, title.Length);
        if (length > 0)
        {
            return new string(title, 0, length);
        }

        _ = NativeMethods.GetWindowThreadProcessId(window, out var processId);
        try
        {
            using var process = Process.GetProcessById((int)processId);
            return process.ProcessName;
        }
        catch (ArgumentException)
        {
            // The window's process ended since Windows named it.
            return null;
        }
    }
}
