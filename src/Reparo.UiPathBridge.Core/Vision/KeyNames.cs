using static Reparo.UiPathBridge.Core.Vision.NativeMethods;

namespace Reparo.UiPathBridge.Core.Vision;

/// <summary>The key names Reparo's agent writes, pyautogui's, as the Playwright Bridge reads them.</summary>
internal static class KeyNames
{
    private static readonly Dictionary<string, Key> Named = KeysByName();

    private static readonly Dictionary<string, char> Symbols = new(StringComparer.OrdinalIgnoreCase)
    {
        ["minus"] = '-',
        ["dash"] = '-',
        ["hyphen"] = '-',
        ["plus"] = '+',
        ["equal"] = '=',
        ["equals"] = '=',
        ["comma"] = ',',
        ["period"] = '.',
        ["dot"] = '.',
        ["slash"] = '/',
        ["backslash"] = '\\',
        ["semicolon"] = ';',
        ["quote"] = '\'',
        ["apostrophe"] = '\'',
        ["backtick"] = '`',
        ["grave"] = '`',
        ["tilde"] = '~',
    };

    /// <summary>
    /// Splits a hotkey into its key names: <c>ctrl a</c>, <c>ctrl+shift+s</c> and <c>ctrl + shift + s</c> alike, with a
    /// <c>+</c> or <c>-</c> that is itself the key kept as one.
    /// </summary>
    public static IReadOnlyList<string> SplitHotkey(string hotkey)
    {
        var names = new List<string>();
        var chunks = hotkey.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        for (var index = 0; index < chunks.Length; index++)
        {
            var chunk = chunks[index];
            if (chunk == "+" && index > 0 && index < chunks.Length - 1)
            {
                continue;
            }

            if (chunk.Length == 1)
            {
                names.Add(chunk);
                continue;
            }

            var name = "";
            for (var at = 0; at < chunk.Length; at++)
            {
                var character = chunk[at];
                var separates = character is '+' or '-' && name.Length > 0 && at + 1 < chunk.Length && name[^1] is not ('+' or '-');
                if (separates)
                {
                    names.Add(name);
                    name = "";
                }
                else
                {
                    name += character;
                }
            }

            if (name.Length > 0)
            {
                names.Add(name);
            }
        }

        return names;
    }

    /// <summary>
    /// The key a name means. A single character is the key that types it on <paramref name="layout"/>, unshifted:
    /// <c>ctrl A</c> is Ctrl and the A key. Refuses a name it doesn't know.
    /// </summary>
    public static Key Resolve(string name, IntPtr layout)
    {
        if (Named.TryGetValue(name, out var key))
        {
            return key;
        }

        var character = Symbols.TryGetValue(name, out var symbol) ? symbol : name.Length == 1 ? name[0] : (char?)null;
        if (character is null)
        {
            throw new ActionRefusedException($"unknown key '{name}'");
        }

        var scan = VkKeyScanEx(character.Value, layout);
        return scan == -1
            ? throw new ActionRefusedException($"the key '{name}' isn't on the keyboard layout")
            : new Key((ushort)(scan & 0xFF));
    }

    private static Dictionary<string, Key> KeysByName()
    {
        var keys = new Dictionary<string, Key>(StringComparer.OrdinalIgnoreCase);
        void Add(Key key, params string[] names)
        {
            foreach (var name in names)
            {
                keys[name] = key;
            }
        }

        Add(new(0xA2), "ctrl", "control", "ctl", "ctrlleft", "lctrl");
        Add(new(0xA3, Extended: true), "ctrlright", "rctrl");
        Add(new(0xA0), "shift", "shiftleft", "lshift");
        Add(new(0xA1), "shiftright", "rshift");
        Add(new(0xA4), "alt", "option", "opt", "altleft", "lalt");
        Add(new(0xA5, Extended: true), "altright", "ralt", "altgr");
        Add(new(0x5B, Extended: true), "win", "winleft", "windows", "cmd", "command", "meta", "super");
        Add(new(0x5C, Extended: true), "winright");
        Add(Key.Enter, "enter", "return");
        Add(new(0x1B), "esc", "escape");
        Add(Key.Tab, "tab");
        Add(new(0x20), "space", "spacebar", " ");
        Add(new(0x08), "backspace", "bksp");
        Add(new(0x2E, Extended: true), "delete", "del");
        Add(new(0x2D, Extended: true), "insert", "ins");
        Add(new(0x26, Extended: true), "up", "arrowup", "uparrow");
        Add(new(0x28, Extended: true), "down", "arrowdown", "downarrow");
        Add(new(0x25, Extended: true), "left", "arrowleft", "leftarrow");
        Add(new(0x27, Extended: true), "right", "arrowright", "rightarrow");
        Add(new(0x21, Extended: true), "pageup", "page_up", "pgup");
        Add(new(0x22, Extended: true), "pagedown", "page_down", "pgdown");
        Add(new(0x24, Extended: true), "home");
        Add(new(0x23, Extended: true), "end");
        Add(new(0x14), "capslock", "caps_lock");
        Add(new(0x90, Extended: true), "numlock", "num_lock");
        Add(new(0x91), "scrolllock", "scroll_lock");
        Add(new(0x2C, Extended: true), "printscreen");
        Add(new(0x5D, Extended: true), "apps");
        for (var number = 1; number <= 24; number++)
        {
            Add(new((ushort)(0x70 + number - 1)), $"f{number}");
        }

        return keys;
    }
}
