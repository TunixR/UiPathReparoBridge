using static Reparo.UiPathBridge.Core.Vision.NativeMethods;

namespace Reparo.UiPathBridge.Core.Vision;

/// <summary>Keys sent to the window in the foreground, with the keys Reparo holds down kept until it lifts them or the Recovery ends.</summary>
internal sealed class Keyboard
{
    private const ushort LeftControlScan = 0x1D;
    private const ushort RightAltScan = 0x38;
    private const ushort LeftShiftScan = 0x2A;
    private const int Pressed = 0x80;

    // The application reads the clipboard only when it handles Ctrl+V; restoring the old text earlier would paste that.
    private static readonly TimeSpan PasteSettles = TimeSpan.FromMilliseconds(300);

    // An application that falls behind the keyboard queue may drop or reorder characters.
    private static readonly TimeSpan BetweenCharacters = TimeSpan.FromMilliseconds(5);

    private readonly List<Key> held = new();

    public void Down(Key key)
    {
        Press(key, up: false);
        if (!held.Contains(key))
        {
            held.Add(key);
        }
    }

    public void Up(Key key)
    {
        Press(key, up: true);
        _ = held.Remove(key);
    }

    /// <summary>
    /// Types <paramref name="text"/> exactly, whatever keys Reparo holds down: a newline is Enter and a tab is Tab.
    /// <see cref="TypeMethod.Keys"/> sends the key that makes each character on the window's layout, Shift and AltGr
    /// included, and Unicode for the rest; <see cref="TypeMethod.Paste"/> pastes it and puts back the clipboard's text.
    /// </summary>
    public void Type(string text, TypeMethod method)
    {
        var lifted = held.ToList();
        foreach (var key in lifted)
        {
            Press(key, up: true);
        }

        try
        {
            if (method == TypeMethod.Paste)
            {
                Paste(text);
            }
            else
            {
                TypeEach(text, method == TypeMethod.Keys ? ForegroundLayout() : null);
            }
        }
        finally
        {
            foreach (var key in lifted)
            {
                Press(key, up: false);
            }
        }
    }

    public void ReleaseHeld()
    {
        foreach (var key in Enumerable.Reverse(held).ToList())
        {
            Up(key);
        }
    }

    public static IntPtr ForegroundLayout() => GetKeyboardLayout(GetWindowThreadProcessId(GetForegroundWindow(), out _));

    private static void TypeEach(string text, IntPtr? layout)
    {
        foreach (var character in text.Replace("\r", "", StringComparison.Ordinal))
        {
            if (character is '\n' or '\t')
            {
                Tap(character == '\n' ? Key.Enter : Key.Tab);
            }
            else if (layout is not { } keys || !TypeByKey(character, keys))
            {
                Inputs.Send(Inputs.Keyboard(0, character, KeyUnicode), Inputs.Keyboard(0, character, KeyUnicode | KeyUp));
            }

            Thread.Sleep(BetweenCharacters);
        }
    }

    /// <summary>
    /// Sends the scan codes of the key, plus Shift or AltGr, that makes <paramref name="character"/> on
    /// <paramref name="layout"/>. A character it can't make so sends nothing: one a dead key composes, and a dead key's
    /// own, which would wait to compose with the next.
    /// </summary>
    private static bool TypeByKey(char character, IntPtr layout)
    {
        var made = VkKeyScanEx(character, layout);
        if (made == -1)
        {
            return false;
        }

        var shift = (made & 0x100) != 0;
        var control = (made & 0x200) != 0;
        var alt = (made & 0x400) != 0;

        // Ctrl alone makes control characters, and the higher bits are keys such as Hankaku: Unicode serves those better.
        if ((made & 0xF800) != 0 || control != alt)
        {
            return false;
        }

        var virtualKey = (uint)(made & 0xFF);
        var scan = (ushort)MapVirtualKeyEx(virtualKey, VirtualKeyToScanCode, layout);
        if (scan == 0 || !Makes(virtualKey, scan, shift, control, layout, character))
        {
            return false;
        }

        var modifiers = new List<(ushort Scan, bool Extended)>();
        if (control)
        {
            // AltGr is left Ctrl plus right Alt, as the keyboard driver sends it.
            modifiers.Add((LeftControlScan, false));
            modifiers.Add((RightAltScan, true));
        }

        if (shift)
        {
            modifiers.Add((LeftShiftScan, false));
        }

        var events = modifiers.Select(modifier => Scan(modifier.Scan, modifier.Extended, up: false))
            .Append(Scan(scan, extended: false, up: false))
            .Append(Scan(scan, extended: false, up: true))
            .Concat(Enumerable.Reverse(modifiers).Select(modifier => Scan(modifier.Scan, modifier.Extended, up: true)));
        Inputs.Send(events.ToArray());
        return true;
    }

    private static bool Makes(uint virtualKey, ushort scan, bool shift, bool altGr, IntPtr layout, char character)
    {
        var state = new byte[256];
        if (shift)
        {
            state[0x10] = Pressed;
        }

        if (altGr)
        {
            state[0x11] = state[0x12] = state[0xA2] = state[0xA5] = Pressed;
        }

        var made = new char[4];
        return ToUnicodeEx(virtualKey, scan, state, made, made.Length, KeepKeyboardState, layout) == 1 && made[0] == character;
    }

    private static NativeMethods.Input Scan(ushort scan, bool extended, bool up) =>
        Inputs.Keyboard(0, scan, KeyScanCode | (extended ? KeyExtended : 0) | (up ? KeyUp : 0));

    private static void Paste(string text)
    {
        var enter = text.EndsWith('\n');
        var before = ClipboardText.Replace(enter ? text[..^1] : text);
        try
        {
            Tap(Key.LeftControl, Key.V);
            Thread.Sleep(PasteSettles);
        }
        finally
        {
            ClipboardText.Restore(before);
        }

        if (enter)
        {
            Tap(Key.Enter);
        }
    }

    public static void Tap(params Key[] keys)
    {
        foreach (var key in keys)
        {
            Press(key, up: false);
        }

        foreach (var key in keys.Reverse())
        {
            Press(key, up: true);
        }
    }

    private static void Press(Key key, bool up)
    {
        var scan = (ushort)MapVirtualKeyEx(key.VirtualKey, VirtualKeyToScanCode, ForegroundLayout());
        Inputs.Send(Inputs.Keyboard(key.VirtualKey, scan, (key.Extended ? KeyExtended : 0) | (up ? KeyUp : 0)));
    }
}
