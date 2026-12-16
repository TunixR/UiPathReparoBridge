using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

public sealed class ReparoContinue : ReparoJump
{
    internal override Shape Shape => Shape.Continue;
}
