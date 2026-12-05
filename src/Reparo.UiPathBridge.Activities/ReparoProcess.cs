using System.Activities;
using Reparo.UiPathBridge.Core;
using UiPath.Robot.Activities.Api;
using TraceEventType = System.Diagnostics.TraceEventType;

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
        var runtime = context.GetExtension<IExecutorRuntime>();
        var job = runtime.RunningJobInformation;
        var ids = new BlockIds(root!, new WorkflowFile(job.ProjectDirectory, job.WorkflowFilePath));
        var reparo = context.GetExtension<IRecoveryClient>() ?? Settings.ClientFrom(ReadSetting, Log);
        var run = new Run(BlockTree.DefinitionOf(this, ids), reparo, Log);
        context.Properties.Add(nameof(CurrentRun), new CurrentRun(run, ids));
        base.Execute(context);

        void Log(TraceEventType level, string message) => runtime.LogMessage(new() { EventType = level, Message = message });
    }

    private protected override void Completing(NativeActivityContext context)
    {
        var run = CurrentRun.Of(context).Run;
        WaitFor(context, _ => run.EndAsync(RunEnd.ReachedEnd));
    }

    private protected override void ChildFaulted(NativeActivityFaultContext context, Exception exception, ActivityInstance child)
    {
        // Catching the exception to wait without blocking would replace the failed activity in the UiPath Robot's error
        // trace with this one.
        var end = Failure.IsBusinessException(exception) ? RunEnd.BusinessException : RunEnd.Failure;
        CurrentRun.Of(context).Run.EndAsync(end).GetAwaiter().GetResult();
    }

    // A variable set after the UiPath Robot started is only in the registry.
    private static string? ReadSetting(string name) =>
        Environment.GetEnvironmentVariable(name)
        ?? Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User)
        ?? Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Machine);
}
