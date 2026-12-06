using System.Runtime.InteropServices;
using static Reparo.UiPathBridge.Core.Vision.NativeMethods;

namespace Reparo.UiPathBridge.Core.Vision;

/// <summary>
/// Windows drops input to a window of a process above the sender's integrity level without telling the sender, so the
/// Bridge refuses such an action before sending anything.
/// </summary>
internal static class Elevation
{
    private const int SystemIntegrity = 0x4000;

    private static readonly Lazy<int> Ours = new(() => IntegrityOf(GetCurrentProcess()));

    public static void CheckWindowAt(int x, int y) =>
        Check(GetAncestor(WindowFromPoint(new Point { X = x, Y = y }), RootAncestor), $"at ({x}, {y})");

    public static void CheckForeground() => Check(GetForegroundWindow(), "in the foreground");

    private static void Check(IntPtr window, string where)
    {
        if (window == IntPtr.Zero)
        {
            return;
        }

        _ = GetWindowThreadProcessId(window, out var processId);
        var process = OpenProcess(QueryLimitedInformation, inherit: false, processId);

        // A process the Robot may not even query is a system or protected one.
        var theirs = process == IntPtr.Zero ? SystemIntegrity : IntegrityOf(process);
        if (process != IntPtr.Zero)
        {
            _ = CloseHandle(process);
        }

        if (theirs > Ours.Value)
        {
            throw new ActionRefusedException(
                $"the window {where} runs elevated (integrity 0x{theirs:X}, above the UiPath Robot's 0x{Ours.Value:X}), so Windows would drop the input");
        }
    }

    private static int IntegrityOf(IntPtr process)
    {
        if (!OpenProcessToken(process, TokenQuery, out var token))
        {
            return SystemIntegrity;
        }

        try
        {
            _ = GetTokenInformation(token, TokenIntegrityLevel, IntPtr.Zero, 0, out var length);
            var label = Marshal.AllocHGlobal(length);
            try
            {
                if (!GetTokenInformation(token, TokenIntegrityLevel, label, length, out _))
                {
                    return SystemIntegrity;
                }

                var sid = Marshal.ReadIntPtr(label);
                var last = Marshal.ReadByte(GetSidSubAuthorityCount(sid)) - 1;
                return Marshal.ReadInt32(GetSidSubAuthority(sid, (uint)last));
            }
            finally
            {
                Marshal.FreeHGlobal(label);
            }
        }
        finally
        {
            _ = CloseHandle(token);
        }
    }
}
