using System.Runtime.InteropServices;
using static Reparo.UiPathBridge.Core.Vision.NativeMethods;

namespace Reparo.UiPathBridge.Core.Vision;

internal static class ClipboardText
{
    private const int OpenAttempts = 10;

    // Another program, a clipboard manager or the app that was just pasted into, may hold the clipboard for a moment.
    private static readonly TimeSpan HeldElsewhere = TimeSpan.FromMilliseconds(20);

    /// <summary>Puts <paramref name="text"/> on the clipboard and returns the text it held before, or null when it held none.</summary>
    public static string? Replace(string text)
    {
        using var clipboard = Opened.Open();
        var before = Read();
        Write(text);
        return before;
    }

    public static void Restore(string? text)
    {
        using var clipboard = Opened.Open();
        if (text is null)
        {
            _ = EmptyClipboard();
        }
        else
        {
            Write(text);
        }
    }

    private static string? Read()
    {
        if (!IsClipboardFormatAvailable(UnicodeText) || GetClipboardData(UnicodeText) is var data && data == IntPtr.Zero)
        {
            return null;
        }

        var locked = GlobalLock(data);
        if (locked == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStringUni(locked);
        }
        finally
        {
            _ = GlobalUnlock(data);
        }
    }

    private static void Write(string text)
    {
        _ = EmptyClipboard();
        var memory = GlobalAlloc(MovableMemory, (UIntPtr)((text.Length + 1) * sizeof(char)));
        var locked = memory == IntPtr.Zero ? IntPtr.Zero : GlobalLock(memory);
        if (locked == IntPtr.Zero)
        {
            _ = GlobalFree(memory);
            throw new ActionRefusedException("Windows had no memory for the clipboard");
        }

        Marshal.Copy(text.ToCharArray(), 0, locked, text.Length);
        Marshal.WriteInt16(locked, text.Length * sizeof(char), 0);
        _ = GlobalUnlock(memory);
        if (SetClipboardData(UnicodeText, memory) == IntPtr.Zero)
        {
            var error = Marshal.GetLastWin32Error();
            _ = GlobalFree(memory);
            throw new ActionRefusedException($"Windows didn't take the text onto the clipboard (error {error})");
        }
    }

    private readonly struct Opened : IDisposable
    {
        public static Opened Open()
        {
            for (var attempt = 1; attempt <= OpenAttempts; attempt++)
            {
                if (OpenClipboard(IntPtr.Zero))
                {
                    return default;
                }

                Thread.Sleep(HeldElsewhere);
            }

            throw new ActionRefusedException("another program holds the clipboard");
        }

        public void Dispose() => _ = CloseClipboard();
    }
}
