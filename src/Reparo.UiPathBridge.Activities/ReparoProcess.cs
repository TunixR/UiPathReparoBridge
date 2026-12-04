using System.Activities;
using Reparo.UiPathBridge.Core;
using UiPath.Robot.Activities.Api;

namespace Reparo.UiPathBridge.Activities;

public sealed class ReparoProcess : ReparoContainer
{
    private Activity? root;

    protected override void CacheMetadata(NativeActivityMetadata metadata)
    {
        base.CacheMetadata(metadata);
        root = metadata.Environment.Root;
    }

    protected override void Execute(NativeActivityContext context)
    {
        var job = context.GetExtension<IExecutorRuntime>().RunningJobInformation;
        var ids = new BlockIds(root!, new WorkflowFile(job.ProjectDirectory, job.WorkflowFilePath));
        context.Properties.Add(nameof(BlockDefinition), BlockTree.DefinitionOf(this, ids));
        base.Execute(context);
    }
}
