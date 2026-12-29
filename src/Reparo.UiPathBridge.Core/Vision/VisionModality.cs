using System.Diagnostics;
using System.Text.Json;

namespace Reparo.UiPathBridge.Core.Vision;

/// <summary>
/// Reparo sees the monitor that held the foreground window when the Recovery started, and acts on it with the mouse
/// and keyboard, through <c>SendInput</c>, as the user would.
/// </summary>
public sealed class VisionModality : IModality
{
    private static readonly ActionInput OnElement = ActionInput.Point("point", "A point on the UI element.");
    private static readonly ActionInput HeldKey = ActionInput.Text("key", "Key name, e.g. 'shift', 'ctrl', 'alt'.");

    private static readonly Dictionary<string, ScrollDirection> Directions = new()
    {
        ["up"] = ScrollDirection.Up,
        ["down"] = ScrollDirection.Down,
        ["left"] = ScrollDirection.Left,
        ["right"] = ScrollDirection.Right,
    };

    private static readonly VisionAction[] Table =
    {
        new(new("click", "Left-click on a UI element.", OnElement),
            (vision, inputs) => Mouse.Click(vision.Aim(inputs, "point"), Button.Left, times: 1)),
        new(new("double_click", "Double left-click on a UI element.", OnElement),
            (vision, inputs) => Mouse.Click(vision.Aim(inputs, "point"), Button.Left, times: 2)),
        new(new("right_click", "Right-click on a UI element.", OnElement),
            (vision, inputs) => Mouse.Click(vision.Aim(inputs, "point"), Button.Right, times: 1)),
        new(new("hover", "Move the mouse cursor over a UI element without clicking.", OnElement),
            (vision, inputs) => Mouse.Move(vision.Aim(inputs, "point"))),
        new(new("type_text", "Type text into the currently focused input field.",
                ActionInput.Text("content", "Text to type. Use \\n at the end to submit (press Enter).")),
            (vision, inputs) => vision.TypeText(TextIn(inputs, "content"))),
        new(new("hotkey",
                "Press a keyboard shortcut (e.g. 'ctrl c', 'alt f4', 'ctrl -' to zoom out, 'ctrl +' to zoom in). Split keys with a space, use lowercase, max 3 keys. "
                    + "Key names: ctrl, shift, alt, win, enter, esc, tab, space, backspace, delete, up, down, left, right, pageup, pagedown, home, end, f1-f12, "
                    + "or the character itself (a, 1, -, +, =).",
                ActionInput.Text("key", "Space-separated key names in lowercase, e.g. 'ctrl v' or 'ctrl shift s'.")),
            (_, inputs) => PressHotkey(TextIn(inputs, "key"))),
        new(new("key_down", "Press and hold a keyboard key.", HeldKey),
            (vision, inputs) => SendUnlessElevated(KeyIn(inputs), vision.keyboard.Down)),
        new(new("key_up", "Release a keyboard key that was held down.", HeldKey),
            (vision, inputs) => SendUnlessElevated(KeyIn(inputs), vision.keyboard.Up)),
        new(new("scroll", "Scroll in the given direction ('up', 'down', 'left', 'right') at a screen location.",
                ActionInput.OneOf("direction", "The direction to scroll.", Directions.Keys.ToArray()),
                ActionInput.Point("point", "A point inside the area to scroll (the page, a list, or a specific element).")),
            (vision, inputs) =>
            {
                var direction = DirectionIn(inputs);
                Mouse.Scroll(vision.Aim(inputs, "point"), direction);
            }),
        new(new("drag", "Click and drag from one screen location to another.",
                ActionInput.Point("start", "Drag origin."),
                ActionInput.Point("end", "Drag destination.")),
            (vision, inputs) =>
            {
                var from = vision.Aim(inputs, "start");
                Mouse.Drag(from, vision.Aim(inputs, "end"));
            }),
    };

    private readonly TypeMethod typeMethod;
    private readonly Action<TraceEventType, string> log;
    private readonly Keyboard keyboard = new();
    private readonly Display started;
    private Display? shot;
    private bool captureFails;

    public VisionModality(TypeMethod typeMethod, Action<TraceEventType, string> log)
    {
        this.typeMethod = typeMethod;
        this.log = log;
        using var pixels = PhysicalPixels.Pin();
        started = Display.OfForegroundWindow();
        if (Display.Count > 1)
        {
            log(TraceEventType.Warning, $"Reparo sees only {started.Device}, one of this machine's {Display.Count} monitors");
        }
    }

    public static IReadOnlyList<RecoveryActionDefinition> Definitions { get; } = Table.Select(action => action.Definition).ToList();

    internal Func<Display, byte[]?> Capture { get; init; } = Jpeg.Of;

    public string Name => "vision";

    public IReadOnlyList<RecoveryActionDefinition> Actions => Definitions;

    public Observation Observe()
    {
        using var pixels = PhysicalPixels.Pin();
        Desktop.Check();
        if (Display.Named(started.Device) is { } display && Capture(display) is { } screenshot)
        {
            shot = display;
            captureFails = false;
            return new(Text: null, screenshot);
        }

        // One Observation takes several captures, and each may fail.
        if (!captureFails)
        {
            log(TraceEventType.Warning, "The screen could not be captured, so Reparo gets no screenshot");
        }

        shot = null;
        captureFails = true;
        return new("The screen could not be captured.", Jpeg: null);
    }

    public ActionReply Act(string actionType, JsonElement inputs)
    {
        using var pixels = PhysicalPixels.Pin();
        Desktop.Check();
        try
        {
            Table.First(action => action.Definition.Name == actionType).Perform(this, inputs);
            return ActionReply.Done(actionType);
        }
        catch (ActionRefusedException refused)
        {
            return ActionReply.Refused(actionType, refused.Reason);
        }
    }

    public void Release() => keyboard.ReleaseHeld();

    private static ScrollDirection DirectionIn(JsonElement inputs)
    {
        var direction = TextIn(inputs, "direction");
        return Directions.TryGetValue(direction, out var known)
            ? known
            : throw new ActionRefusedException($"Invalid scroll direction: {direction}. Must be one of: {string.Join(", ", Directions.Keys)}");
    }

    private static string TextIn(JsonElement inputs, string field) =>
        inputs.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : throw new ActionRefusedException($"{field} must be text");

    private static Key KeyIn(JsonElement inputs)
    {
        var raw = TextIn(inputs, "key");

        // A bare space is the space bar.
        var name = raw == " " ? raw : raw.Trim();
        return name.Length == 0 ? throw new ActionRefusedException("key must name a key") : KeyNames.Resolve(name, Keyboard.ForegroundLayout());
    }

    private static void PressHotkey(string hotkey)
    {
        var layout = Keyboard.ForegroundLayout();
        var keys = KeyNames.SplitHotkey(hotkey).Select(name => KeyNames.Resolve(name, layout)).ToArray();
        if (keys.Length == 0)
        {
            throw new ActionRefusedException("key must name one or more keys");
        }

        SendUnlessElevated(keys, Keyboard.Tap);
    }

    private static void SendUnlessElevated<T>(T keys, Action<T> send)
    {
        Elevation.CheckForeground();
        send(keys);
    }

    private void TypeText(string text) => SendUnlessElevated(text, content => keyboard.Type(content, typeMethod));

    private AimedPoint Aim(JsonElement inputs, string field) => AimedPoint.At(inputs, field, shot);

    private sealed record VisionAction(RecoveryActionDefinition Definition, Action<VisionModality, JsonElement> Perform);
}
