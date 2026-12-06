namespace Reparo.UiPathBridge.Core.Vision;

/// <summary>Pins the calling thread to per-monitor-v2 DPI awareness until disposed, so every rectangle, point and capture is in physical pixels.</summary>
internal readonly struct PhysicalPixels : IDisposable
{
    private readonly IntPtr previous;

    private PhysicalPixels(IntPtr previous)
    {
        this.previous = previous;
    }

    // The UiPath Robot's Executor declares per-monitor v2 today, but a host that doesn't would see a scaled screen.
    public static PhysicalPixels Pin() => new(NativeMethods.SetThreadDpiAwarenessContext(NativeMethods.PerMonitorAwareV2));

    public void Dispose()
    {
        if (previous != IntPtr.Zero)
        {
            _ = NativeMethods.SetThreadDpiAwarenessContext(previous);
        }
    }
}
