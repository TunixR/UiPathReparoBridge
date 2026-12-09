using static Reparo.UiPathBridge.Core.Vision.NativeMethods;

namespace Reparo.UiPathBridge.Core.Vision;

internal enum Button
{
    Left,
    Right,
}

internal enum ScrollDirection
{
    Up,
    Down,
    Left,
    Right,
}

internal static class Mouse
{
    private const int DragMoves = 20;
    private const int Notches = 3;
    private const int Notch = 120;

    // An application may act on the pointer arriving, such as a menu that opens on hover, before it takes the button.
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(30);
    private static readonly TimeSpan BeforeDragging = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan BetweenMoves = TimeSpan.FromMilliseconds(10);
    private static readonly TimeSpan BetweenNotches = TimeSpan.FromMilliseconds(20);

    public static void Move(AimedPoint point)
    {
        int Normalised(int at, int origin, int extent) => (int)((((at - origin) * 2L) + 1) * 65536 / (2L * extent));

        // Absolute input is on a 0–65535 scale across the virtual desktop; aiming at the pixel's centre keeps rounding on it.
        var x = Normalised(point.X, GetSystemMetrics(VirtualScreenLeft), GetSystemMetrics(VirtualScreenWidth));
        var y = Normalised(point.Y, GetSystemMetrics(VirtualScreenTop), GetSystemMetrics(VirtualScreenHeight));
        Inputs.Send(Inputs.Mouse(MouseMove | MouseAbsolute | MouseVirtualDesk, x, y));
    }

    public static void Click(AimedPoint point, Button button, int times)
    {
        var (down, up) = button switch
        {
            Button.Left => (MouseLeftDown, MouseLeftUp),
            Button.Right => (MouseRightDown, MouseRightUp),
        };
        Move(point);
        Thread.Sleep(Settle);
        Inputs.Send(Enumerable.Repeat(new[] { Inputs.Mouse(down), Inputs.Mouse(up) }, times).SelectMany(click => click).ToArray());
    }

    public static void Drag(AimedPoint from, AimedPoint to)
    {
        Move(from);
        Thread.Sleep(BeforeDragging);
        Inputs.Send(Inputs.Mouse(MouseLeftDown));
        try
        {
            for (var move = 1; move <= DragMoves; move++)
            {
                Move(from.Towards(to, move, DragMoves));
                Thread.Sleep(BetweenMoves);
            }
        }
        finally
        {
            Inputs.Send(Inputs.Mouse(MouseLeftUp));
        }
    }

    public static void Scroll(AimedPoint point, ScrollDirection direction)
    {
        var (wheel, notch) = direction switch
        {
            ScrollDirection.Up => (MouseWheel, Notch),
            ScrollDirection.Down => (MouseWheel, -Notch),
            ScrollDirection.Left => (MouseHorizontalWheel, -Notch),
            ScrollDirection.Right => (MouseHorizontalWheel, Notch),
        };
        Move(point);
        Thread.Sleep(Settle);
        for (var turned = 0; turned < Notches; turned++)
        {
            Inputs.Send(Inputs.Mouse(wheel, data: notch));
            Thread.Sleep(BetweenNotches);
        }
    }
}
