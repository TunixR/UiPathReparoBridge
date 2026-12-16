using System.Activities;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

public abstract class ReparoJump : ReparoBlock
{
    internal override IReadOnlyList<BlockArm> Arms => Array.Empty<BlockArm>();

    private protected override Activity? FirstChild(NativeActivityContext context)
    {
        var (run, ids, _) = CurrentRun.Of(context);
        run.Jump(ids.Of(this));
        return null;
    }
}
