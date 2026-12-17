using System.Diagnostics;

namespace Reparo.UiPathBridge.Core;

public sealed class ModelExport
{
    private readonly ModelFormat format;
    private readonly WorkflowFile file;

    public ModelExport(ModelFormat format, WorkflowFile file)
    {
        this.format = format;
        this.file = file;
    }

    /// <summary>The Process model, which holds every Event id. Falls back to <c>bpmn</c>, with a Warning, when the workflow file can't give that.</summary>
    public string Of(BlockDefinition process, IEnumerable<string> sentVariables, Action<TraceEventType, string> log) => format switch
    {
        ModelFormat.Xaml => XamlModel.Of(process, file, sentVariables, problem => log(TraceEventType.Warning, $"The Process model is bpmn, not xaml: {problem}")) ?? BpmnModel.Of(process),
        ModelFormat.Bpmn => BpmnModel.Of(process),
        ModelFormat.Compact => CompactModel.Of(process),
    };
}
