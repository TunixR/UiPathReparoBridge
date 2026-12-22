using System.ComponentModel;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

[Designer(typeof(ReparoContinueDesigner))]
[DisplayName("Reparo Continue")]
[Description("Starts the next pass of the loop around it.")]
public sealed class ReparoContinue : ReparoJump
{
    internal override Shape Shape => Shape.Continue;
}
