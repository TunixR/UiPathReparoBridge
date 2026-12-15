namespace Reparo.UiPathBridge.Core;

public enum Shape
{
    Sequence,
    Choice,
    ForEach,
    While,
    DoWhile,
    Event,
}

public static class Shapes
{
    public static bool IsLoop(this Shape shape) => shape is Shape.ForEach or Shape.While or Shape.DoWhile;
}
