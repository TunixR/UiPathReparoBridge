using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

public sealed class ReparoBreak : ReparoJump
{
    internal override Shape Shape => Shape.Break;
}
