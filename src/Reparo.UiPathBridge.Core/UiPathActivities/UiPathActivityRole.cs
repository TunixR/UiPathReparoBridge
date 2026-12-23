namespace Reparo.UiPathBridge.Core;

/// <summary>What a UiPath activity is among the blocks and activities around it, by its type alone.</summary>
public enum UiPathActivityRole
{
    Step,
    Comment,
    Wrapper,
    Card,
    ControlFlow,
    Loop,
    Jump,
    Invoke,
}
