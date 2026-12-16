namespace Reparo.UiPathBridge.Core;

public sealed record NextStep(StepKind Kind, int Arm = 0, int Pass = 0, string? TargetEventId = null)
{
    public static readonly NextStep RunNextChild = new(StepKind.RunNextChild);

    public static readonly NextStep RunFromStart = new(StepKind.RunFromStart);

    public static readonly NextStep SkipRest = new(StepKind.SkipRest);

    public static readonly NextStep NextPass = new(StepKind.NextPass);
}

public enum StepKind
{
    RunNextChild,
    Enter,
    RunFromStart,
    SkipRest,
    NextPass,
}
