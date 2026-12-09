using System.Runtime.InteropServices;
using static Reparo.UiPathBridge.Core.Vision.NativeMethods;

namespace Reparo.UiPathBridge.Core.Vision;

internal static class Desktop
{
    private const string Default = "Default";

    /// <summary>
    /// Throws <see cref="SessionLostException"/> unless the Robot's session is connected and its input goes to the user's
    /// <c>Default</c> desktop: a locked screen, a UAC prompt and Ctrl+Alt+Del are each a desktop of their own.
    /// </summary>
    public static void Check()
    {
        if (ProcessIdToSessionId((uint)Environment.ProcessId, out var session)
            && WTSQuerySessionInformation(IntPtr.Zero, session, ConnectState, out var state, out _))
        {
            var connected = Marshal.ReadInt32(state) == ActiveSession;
            WTSFreeMemory(state);
            if (!connected)
            {
                throw new SessionLostException("the Windows session is disconnected");
            }
        }

        var desktop = OpenInputDesktop(0, inherit: false, ReadDesktopObjects);
        if (desktop == IntPtr.Zero)
        {
            throw new SessionLostException("the screen is locked or on a secure desktop");
        }

        try
        {
            var buffer = new char[64];
            var name = GetUserObjectInformation(desktop, ObjectName, buffer, buffer.Length * sizeof(char), out _)
                ? new string(buffer.TakeWhile(character => character != '\0').ToArray())
                : "";
            if (!string.Equals(name, Default, StringComparison.OrdinalIgnoreCase))
            {
                throw new SessionLostException($"input goes to the {(name.Length > 0 ? name : "unnamed")} desktop, not {Default}");
            }
        }
        finally
        {
            _ = CloseDesktop(desktop);
        }
    }
}
