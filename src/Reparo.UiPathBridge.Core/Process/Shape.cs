namespace Reparo.UiPathBridge.Core;

public enum Shape
{
    Sequence,
    Choice,
    Switch,
    ForEach,
    While,
    DoWhile,
    Event,
    Break,
    Continue,
}

public static class Shapes
{
    public static bool IsLoop(this Shape shape) => shape is Shape.ForEach or Shape.While or Shape.DoWhile;

    public static bool IsChoice(this Shape shape) => shape is Shape.Choice or Shape.Switch;
}
