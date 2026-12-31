using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using Reparo.UiPathBridge.Core;
using Reparo.UiPathBridge.Core.Vision;

[assembly: CollectionBehavior(DisableTestParallelization = true)]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace Reparo.UiPathBridge.Vision.Tests;

/// <summary>
/// A <see cref="Board"/> on its own thread, pinned to physical pixels, and a vision Modality started once it shows.
/// The test thread keeps its default DPI awareness, so the Modality must pin its own.
/// </summary>
internal sealed class Bench : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DesktopPatience = TimeSpan.FromSeconds(30);
    private static readonly IntPtr PerMonitorAwareV2 = new(-4);
    private readonly Thread thread;

    public Bench(TypeMethod typeMethod = TypeMethod.Keys)
    {
        using var shown = new ManualResetEventSlim();
        Board? board = null;
        thread = new Thread(() =>
        {
            _ = SetThreadDpiAwarenessContext(PerMonitorAwareV2);
            board = new Board();
            board.Shown += (_, _) => shown.Set();
            Application.Run(board);
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        shown.Wait();
        Board = board!;
        On(form => form.Activate());
        WaitUntilTheDesktopTakesInput();
        Logged = new();
        Modality = new VisionModality(typeMethod, (level, message) => Logged.Add($"{level} {message}"));
    }

    public Board Board { get; }

    public VisionModality Modality { get; }

    public List<string> Logged { get; }

    public static void Eventually(Func<bool> condition, string what, Func<string>? seen = null)
    {
        var waited = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(
                waited.Elapsed < Patience,
                $"{what} did not happen in {Patience.TotalSeconds} s{(seen is null ? "" : $"; saw {JsonSerializer.Serialize(seen())}")}");
            Thread.Sleep(20);
        }
    }

    public T On<T>(Func<Board, T> read) => (T)Board.Invoke(read, Board);

    public void On(Action<Board> change) => Board.Invoke(change, Board);

    /// <summary>The whole monitor the board is on, in physical pixels.</summary>
    public Rectangle Monitor => On(form => Screen.FromControl(form).Bounds);

    public Rectangle OnScreen(Func<Board, Control> control) => On(form =>
    {
        var target = control(form);
        return target.RectangleToScreen(target.ClientRectangle);
    });

    /// <summary>The Point Reparo would send for the centre of <paramref name="target"/>, a rectangle on the screen.</summary>
    public object PointOn(Rectangle target)
    {
        var monitor = Monitor;
        return new { x = target.Left - monitor.Left + (target.Width / 2), y = target.Top - monitor.Top + (target.Height / 2) };
    }

    /// <summary>The Point of the pad's client pixel (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public object PadSpot(int x, int y)
    {
        var pad = OnScreen(form => form.Pad);
        return PointOn(new Rectangle(pad.Left + x, pad.Top + y, 1, 1));
    }

    public byte[] Screenshot() => Modality.Observe().Jpeg ?? throw new InvalidOperationException("the screen could not be captured");

    public ActionReply Act(string actionType, object inputs) => Modality.Act(actionType, JsonSerializer.SerializeToElement(inputs));

    /// <summary>An action with inputs written as JSON with single quotes.</summary>
    public ActionReply ActJson(string actionType, string inputs) =>
        Modality.Act(actionType, JsonDocument.Parse(inputs.Replace('\'', '"')).RootElement);

    public string Clipboard
    {
        get => On(_ => System.Windows.Forms.Clipboard.ContainsText() ? System.Windows.Forms.Clipboard.GetText() : "");
        set => On(_ =>
        {
            if (value.Length == 0)
            {
                System.Windows.Forms.Clipboard.Clear();
            }
            else
            {
                System.Windows.Forms.Clipboard.SetText(value);
            }
        });
    }

    public void ClickInto(Func<Board, Control> control)
    {
        _ = Screenshot();
        Assert.Equal(ActionReply.Done("click"), Act("click", new { point = PointOn(OnScreen(control)) }));
        Eventually(() => On(form => control(form).Focused), "focus on the control clicked");
    }

    public static bool Near(string seen, int x, int y)
    {
        var at = seen.Split(',');
        return at.Length == 2
            && Math.Abs(int.Parse(at[0], CultureInfo.InvariantCulture) - x) <= 1
            && Math.Abs(int.Parse(at[1], CultureInfo.InvariantCulture) - y) <= 1;
    }

    /// <summary>
    /// The CI runner's desktop sometimes drops all input for a few seconds, so a test that acted then failed for nothing.
    /// The pointer goes back and forth between two bare spots of the board until the board sees it at each in turn:
    /// Windows also reports a move where the pointer already is when a window opens under it.
    /// </summary>
    private void WaitUntilTheDesktopTakesInput()
    {
        var mover = new VisionModality(TypeMethod.Keys, (_, _) => { });
        _ = mover.Observe();
        var spots = new[] { new Point(200, 300), new Point(260, 360) };
        var points = spots.Select(spot => PointOn(On(form => new Rectangle(form.PointToScreen(spot), new Size(1, 1))))).ToArray();
        var waited = Stopwatch.StartNew();
        for (var (turn, seenInARow) = (0, 0); seenInARow < spots.Length; turn++)
        {
            var spot = spots[turn % spots.Length];
            var reply = mover.Act("hover", JsonSerializer.SerializeToElement(new { point = points[turn % spots.Length] }));
            var sent = Stopwatch.StartNew();
            while (!Near(Board.LastMove, spot.X, spot.Y) && sent.Elapsed < TimeSpan.FromMilliseconds(300))
            {
                Thread.Sleep(20);
            }

            seenInARow = Near(Board.LastMove, spot.X, spot.Y) ? seenInARow + 1 : 0;
            Assert.True(
                waited.Elapsed < DesktopPatience,
                $"the desktop took no input in {DesktopPatience.TotalSeconds} s; the last move got {reply}, and {ForegroundProcess()} holds the foreground");
        }

        mover.Release();
    }

    private static string ForegroundProcess()
    {
        _ = GetWindowThreadProcessId(GetForegroundWindow(), out var id);
        try
        {
            using var process = Process.GetProcessById((int)id);
            return process.ProcessName;
        }
        catch (ArgumentException)
        {
            return $"process {id}";
        }
    }

    public void Dispose()
    {
        Modality.Release();
        On(form => form.Close());
        thread.Join();
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
}
