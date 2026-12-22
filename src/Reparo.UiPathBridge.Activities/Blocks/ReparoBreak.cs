using System.ComponentModel;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

[Designer(typeof(ReparoBreakDesigner))]
[DisplayName("Reparo Break")]
[Description("Leaves the loop around it.")]
public sealed class ReparoBreak : ReparoJump
{
    internal override Shape Shape => Shape.Break;
}
