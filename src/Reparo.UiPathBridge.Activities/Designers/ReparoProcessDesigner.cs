using System.Windows.Media;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

internal sealed class ReparoProcessDesigner : BlockDesigner
{
    public ReparoProcessDesigner()
        : base("P", Color.FromRgb(0x1F, 0x5F, 0xBF))
    {
    }

    private protected override IEnumerable<Badge> Badges()
    {
        var process = (ReparoProcess)Block;
        var caseId = LiveUiPathActivity.WrittenIn(process.CaseId);
        yield return Setting($"Case id: {(string.IsNullOrWhiteSpace(caseId) ? "from the run" : caseId)}");
        yield return Setting(process.Variables.Count == 1 ? "1 Variable" : $"{process.Variables.Count} Variables");
        if (process.Variables.Count(variable => !VariablesCodec.CanCarry(variable.Type)) is > 0 and var keptLive)
        {
            yield return new Badge($"{keptLive} kept live", Badge.Attention);
        }
    }
}
