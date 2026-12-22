using System.Activities.Presentation.Model;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

internal abstract class ReparoJumpDesigner : BlockDesigner
{
    private readonly string effect;

    private protected ReparoJumpDesigner(string letters, string effect)
        : base(letters, BlockIcon.ControlFlow) => this.effect = effect;

    private protected override IEnumerable<Badge> Badges() =>
        Around(ModelItem).Select(item => item.GetCurrentValue()).OfType<ReparoBlock>().Where(block => block.Shape.IsLoop()).Take(1)
            .Select(loop => Setting($"{effect} {loop.DisplayName}"));

    private static IEnumerable<ModelItem> Around(ModelItem item)
    {
        for (var around = item.Parent; around is not null; around = around.Parent)
        {
            yield return around;
        }
    }
}
