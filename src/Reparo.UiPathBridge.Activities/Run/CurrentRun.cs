using System.Activities;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

internal sealed record CurrentRun(Run Run, BlockIds Ids, ProcessVariables Variables)
{
    public static CurrentRun Of(NativeActivityContext context) =>
        (CurrentRun)context.Properties.Find(nameof(CurrentRun));
}
