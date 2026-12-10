using System.Collections.Concurrent;

namespace Reparo.UiPathBridge.Vision.Tests;

/// <summary>A window with something for each action to land on, that writes down what reached it.</summary>
internal sealed class Board : Form
{
    public Board()
    {
        StartPosition = FormStartPosition.Manual;
        Location = new(80, 80);
        ClientSize = new(800, 420);
        TopMost = true;
        KeyPreview = true;
        Writing.SetBounds(10, 10, 380, 200);
        Approve.SetBounds(10, 230, 140, 50);
        Approve.Click += (_, _) => Interlocked.Increment(ref approvals);
        Pad.SetBounds(400, 10, 390, 400);
        Controls.AddRange(new Control[] { Writing, Approve, Pad });
    }

    public TextBox Writing { get; } = new() { Multiline = true, AcceptsReturn = true, AcceptsTab = true };

    public Button Approve { get; } = new() { Text = "Approve" };

    public Pad Pad { get; } = new();

    public ConcurrentQueue<string> KeysDown { get; } = new();

    public int Approvals => Volatile.Read(ref approvals);

    private int approvals;
    private volatile string lastMove = "";

    public string LastMove => lastMove;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        lastMove = $"{e.X},{e.Y}";
        base.OnMouseMove(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        KeysDown.Enqueue(e.KeyData.ToString());
        base.OnKeyDown(e);
    }
}

/// <summary>A magenta area that takes focus and writes down each mouse event, in its own client pixels.</summary>
internal sealed class Pad : Control
{
    private const int HorizontalWheel = 0x020E;
    private volatile string lastMove = "";

    public Pad()
    {
        SetStyle(ControlStyles.Selectable, true);
        BackColor = Color.Magenta;
    }

    public ConcurrentQueue<string> Seen { get; } = new();

    public string LastMove => lastMove;

    protected override void OnMouseDown(MouseEventArgs e)
    {
        _ = Focus();
        Seen.Enqueue($"down {e.Button} {e.X},{e.Y} {ModifierKeys}");
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        Seen.Enqueue($"up {e.Button} {e.X},{e.Y}");
        base.OnMouseUp(e);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        Seen.Enqueue($"double {e.Button} {e.X},{e.Y}");
        base.OnMouseDoubleClick(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        lastMove = $"{e.X},{e.Y}";
        base.OnMouseMove(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        Seen.Enqueue($"wheel {e.Delta}");
        base.OnMouseWheel(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == HorizontalWheel)
        {
            Seen.Enqueue($"hwheel {(short)((long)m.WParam >> 16)}");
        }

        base.WndProc(ref m);
    }
}
