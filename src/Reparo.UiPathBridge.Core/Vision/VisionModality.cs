using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace Reparo.UiPathBridge.Core.Vision;

/// <summary>
/// Reparo sees the monitor that held the foreground window when the Recovery started, and acts on it with the mouse
/// and keyboard, through <c>SendInput</c>, as the user would.
/// </summary>
public sealed class VisionModality : IModality
{
    private const string StartBox = "start_box";
    private const string EndBox = "end_box";

    // WaitHandle.WaitOne takes at most int.MaxValue milliseconds.
    private const double LongestWait = int.MaxValue / 1000;

    private readonly TypeMethod typeMethod;
    private readonly Action<TraceEventType, string> log;
    private readonly Keyboard keyboard = new();
    private readonly Display started;
    private Display? shot;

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

    private enum ActionType
    {
        LeftSingle,
        LeftDouble,
        RightSingle,
        Hover,
        Type,
        Hotkey,
        KeyDown,
        KeyUp,
        Scroll,
        Drag,
        Wait,
    }

    public string Name => "vision";

    public bool Aims(string targetKind) => targetKind == "coordinates";

    public byte[] Observe()
    {
        using var pixels = PhysicalPixels.Pin();
        Desktop.Check();
        var display = Display.Named(started.Device);
        if (display is not null && Jpeg.Of(display) is { } screenshot)
        {
            shot = display;
            return screenshot;
        }

        var size = display ?? started;
        log(TraceEventType.Warning, $"The screen could not be captured, so Reparo sees a blank {size.Width}x{size.Height} screenshot");
        return Jpeg.Blank(size.Width, size.Height);
    }

    public ActionReply Act(string actionType, JsonElement inputs, CancellationToken cancellation)
    {
        using var pixels = PhysicalPixels.Pin();
        Desktop.Check();
        try
        {
            var type = TypeOf(actionType) ?? throw new ActionRefusedException($"Unsupported action_type: {actionType}");
            Perform(type, inputs, cancellation);
            return ActionReply.Done(actionType);
        }
        catch (ActionRefusedException refused)
        {
            return ActionReply.Refused(actionType, refused.Reason);
        }
    }

    public void Release() => keyboard.ReleaseHeld();

    // The aliases are action types Reparo's reference robot also accepts.
    private static ActionType? TypeOf(string actionType) => actionType switch
    {
        "left_single" or "click" => ActionType.LeftSingle,
        "left_double" => ActionType.LeftDouble,
        "right_single" => ActionType.RightSingle,
        "hover" => ActionType.Hover,
        "type" => ActionType.Type,
        "hotkey" => ActionType.Hotkey,
        "keydown" or "press" => ActionType.KeyDown,
        "keyup" or "release" => ActionType.KeyUp,
        "scroll" => ActionType.Scroll,
        "drag" or "select" => ActionType.Drag,
        "wait" => ActionType.Wait,
        _ => null,
    };

    private static ScrollDirection DirectionOf(JsonElement inputs)
    {
        var direction = TextIn(inputs, "direction").ToLowerInvariant();
        return direction switch
        {
            "up" => ScrollDirection.Up,
            "down" => ScrollDirection.Down,
            "left" => ScrollDirection.Left,
            "right" => ScrollDirection.Right,
            _ => throw new ActionRefusedException($"Invalid scroll direction: {direction}. Must be 'up', 'down', 'left', or 'right'."),
        };
    }

    private static string KeysIn(JsonElement inputs) =>
        new[] { "hotkey", "key", "press" }.Select(field => TextIn(inputs, field)).FirstOrDefault(keys => keys.Length > 0) ?? "";

    private static string TextIn(JsonElement inputs, string field) =>
        !inputs.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null ? ""
        : value.ValueKind == JsonValueKind.String ? value.GetString()!
        : throw new ActionRefusedException($"{field} must be text");

    private static TimeSpan WaitIn(JsonElement inputs)
    {
        var given = new[] { "seconds", "duration", "time" }.Select(field => inputs.TryGetProperty(field, out var value) ? value : (JsonElement?)null)
            .FirstOrDefault(value => value is not null);
        var seconds = given switch
        {
            null => 0,
            { ValueKind: JsonValueKind.Number } number => number.GetDouble(),
            { ValueKind: JsonValueKind.String } text when double.TryParse(text.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) => parsed,
            _ => double.NaN,
        };
        if (!double.IsFinite(seconds))
        {
            throw new ActionRefusedException("wait requires a numeric seconds/duration");
        }

        return seconds switch
        {
            < 0 => throw new ActionRefusedException("wait seconds must be non-negative"),
            > LongestWait => throw new ActionRefusedException($"wait seconds must be at most {LongestWait}"),
            _ => TimeSpan.FromSeconds(seconds),
        };
    }

    private static Key SingleKey(JsonElement inputs)
    {
        var raw = KeysIn(inputs);

        // A bare space is the space bar.
        var name = raw == " " ? raw : raw.Trim();
        return name.Length == 0 ? throw new ActionRefusedException("requires a key") : KeyNames.Resolve(name, Keyboard.ForegroundLayout());
    }

    private AimedPoint Aim(JsonElement inputs, string field) => AimedPoint.At(inputs, field, shot);

    private void Perform(ActionType type, JsonElement inputs, CancellationToken cancellation)
    {
        switch (type)
        {
            case ActionType.LeftSingle:
                Mouse.Click(Aim(inputs, StartBox), Button.Left, times: 1);
                break;
            case ActionType.LeftDouble:
                Mouse.Click(Aim(inputs, StartBox), Button.Left, times: 2);
                break;
            case ActionType.RightSingle:
                Mouse.Click(Aim(inputs, StartBox), Button.Right, times: 1);
                break;
            case ActionType.Hover:
                Mouse.Move(Aim(inputs, StartBox));
                break;
            case ActionType.Drag:
                var from = Aim(inputs, StartBox);
                Mouse.Drag(from, Aim(inputs, EndBox));
                break;
            case ActionType.Scroll:
                var direction = DirectionOf(inputs);
                Mouse.Scroll(Aim(inputs, StartBox), direction);
                break;
            case ActionType.Type:
                var text = TextIn(inputs, "content");
                Elevation.CheckForeground();
                keyboard.Type(text, typeMethod);
                break;
            case ActionType.Hotkey:
                var layout = Keyboard.ForegroundLayout();
                var keys = KeyNames.SplitHotkey(KeysIn(inputs)).Select(name => KeyNames.Resolve(name, layout)).ToArray();
                if (keys.Length == 0)
                {
                    throw new ActionRefusedException("hotkey requires one or more keys");
                }

                Elevation.CheckForeground();
                Keyboard.Tap(keys);
                break;
            case ActionType.KeyDown:
                var down = SingleKey(inputs);
                Elevation.CheckForeground();
                keyboard.Down(down);
                break;
            case ActionType.KeyUp:
                var up = SingleKey(inputs);
                Elevation.CheckForeground();
                keyboard.Up(up);
                break;
            case ActionType.Wait:
                _ = cancellation.WaitHandle.WaitOne(WaitIn(inputs));
                break;
            default:
                throw new ActionRefusedException($"Unsupported action_type: {type}");
        }
    }
}
