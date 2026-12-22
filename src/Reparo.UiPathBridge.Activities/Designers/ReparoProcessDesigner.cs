using System.Windows.Media;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

internal sealed class ReparoProcessDesigner : BlockDesigner
{
    public ReparoProcessDesigner()
        : base(new BlockIcon(Color.FromRgb(0x30, 0x75, 0xD2))
            .Line("M3,2 H6 A1,1 0 0 1 7,3 V6 A1,1 0 0 1 6,7 H3 A1,1 0 0 1 2,6 V3 A1,1 0 0 1 3,2 Z")
            .Line("M8,4 H11 A1,1 0 0 1 12,5 V8")
            .Line("M10,9 H13 A1,1 0 0 1 14,10 V13 A1,1 0 0 1 13,14 H10 A1,1 0 0 1 9,13 V10 A1,1 0 0 1 10,9 Z"))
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
