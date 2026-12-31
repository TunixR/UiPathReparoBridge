using System.Runtime.InteropServices;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Vision.Tests;

[Trait("Category", "Vision")]
public sealed class KeyboardTests
{
    private const string Text = "Señal ✓ 🚀 ñ é ü ß ç @ € ~ ^ ` ' \" \\ | [ ] { }\ttab\nnew line ÀÉ 東京 Ω";
    private const int LeftControl = 0xA2;

    public static TheoryData<TypeMethod> TypeMethods => new() { TypeMethod.Keys, TypeMethod.Unicode, TypeMethod.Paste };

    [Theory]
    [MemberData(nameof(TypeMethods))]
    public void TextArrivesExactlyWithEachTypeMethod(TypeMethod method)
    {
        using var bench = new Bench(method);
        bench.ClickInto(form => form.Writing);

        Assert.Equal(ActionReply.Done("type_text"), bench.Act("type_text", new { content = Text + "\n" }));

        Bench.Eventually(() => Written(bench) == Text + "\n", "the text", () => Written(bench));
    }

    [Theory]
    [InlineData("kept on the clipboard ✓")]
    [InlineData("")]
    public void APastePutsBackTheClipboardsText(string before)
    {
        using var bench = new Bench(TypeMethod.Paste);
        bench.Clipboard = before;
        bench.ClickInto(form => form.Writing);

        Assert.Equal(ActionReply.Done("type_text"), bench.Act("type_text", new { content = "pasted" }));

        Bench.Eventually(() => Written(bench) == "pasted", "the pasted text", () => Written(bench));
        Assert.Equal(before, bench.Clipboard);
    }

    [Fact]
    public void AHotkeyPressesItsKeysTogether()
    {
        using var bench = new Bench();
        bench.ClickInto(form => form.Writing);
        _ = bench.Act("type_text", new { content = "draft" });

        Assert.Equal(ActionReply.Done("hotkey"), bench.Act("hotkey", new { key = "ctrl a" }));
        _ = bench.Act("type_text", new { content = "final" });

        // Ctrl+A selected "draft" for "final" to replace; an A alone would have left "draftafinal".
        Bench.Eventually(() => Written(bench) == "final", "the text replaced", () => Written(bench));
    }

    [Fact]
    public void TextTypedWhileReparoHoldsAKeyIsTypedAsWritten()
    {
        using var bench = new Bench();
        bench.ClickInto(form => form.Writing);

        Assert.Equal(ActionReply.Done("key_down"), bench.Act("key_down", new { key = "shift" }));
        _ = bench.Act("type_text", new { content = "quiet" });
        _ = bench.Act("click", new { point = bench.PadSpot(50, 50) });
        Assert.Equal(ActionReply.Done("key_up"), bench.Act("key_up", new { key = "shift" }));

        Bench.Eventually(() => Written(bench) == "quiet", "the text", () => Written(bench));
        Bench.Eventually(() => bench.Board.Pad.Seen.Any(seen => seen.StartsWith("down Left ", StringComparison.Ordinal) && seen.EndsWith(" Shift", StringComparison.Ordinal)), "a shift-click");
    }

    [Fact]
    public void KeysReparoHoldsAreLiftedWhenTheRecoveryEnds()
    {
        var bench = new Bench();
        bench.ClickInto(form => form.Writing);
        _ = bench.Act("key_down", new { key = "ctrl" });
        Bench.Eventually(() => IsDown(LeftControl), "Ctrl down");

        bench.Dispose();

        Bench.Eventually(() => !IsDown(LeftControl), "Ctrl up");
    }

    private static string Written(Bench bench) => bench.On(form => form.Writing.Text).Replace("\r\n", "\n", StringComparison.Ordinal);

    private static bool IsDown(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);
}
