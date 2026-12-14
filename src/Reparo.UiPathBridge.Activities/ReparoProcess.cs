using System.Activities;
using System.Collections.ObjectModel;
using Reparo.UiPathBridge.Core;
using Reparo.UiPathBridge.Core.Vision;
using UiPath.Robot.Activities.Api;
using TraceEventType = System.Diagnostics.TraceEventType;

namespace Reparo.UiPathBridge.Activities;

public sealed class ReparoProcess : ReparoContainer
{
    private Activity? root;

    public Collection<Variable> Variables { get; } = new();

    protected override void CacheMetadata(NativeActivityMetadata metadata)
    {
        base.CacheMetadata(metadata);
        root = metadata.Environment.Root;
        metadata.AddDefaultExtensionProvider(() => new UiTracker());
    }

    protected override void Execute(NativeActivityContext context)
    {
        var runtime = context.GetExtension<IExecutorRuntime>();
        var job = runtime.RunningJobInformation;
        var file = new WorkflowFile(job.ProjectDirectory, job.WorkflowFilePath);
        var ids = new BlockIds(root!, file);
        var injected = context.GetExtension<IRecoveryClient>();
        var settings = injected is null ? Settings.Read(ReadSetting, Log) : null;
        var typeMethod = settings?.TypeMethod ?? TypeMethod.Keys;
        var startModalities = context.GetExtension<StartModalities>() ?? (log => new Modalities(new VisionModality(typeMethod, log)));
        var modelExport = new ModelExport(settings?.ModelFormat ?? ModelFormat.Xaml, file);
        var run = new Run(BlockTree.DefinitionOf(this, ids), modelExport, injected ?? settings?.Client(), startModalities, Log);
        var variables = new ProcessVariables(context, Variables);
        run.Start(variables.Read());
        context.Properties.Add(nameof(CurrentRun), new CurrentRun(run, ids, variables));
        context.GetExtension<UiTracker>().Follow(
            root!,
            context.GetExtension<ForegroundApplication>() ?? ForegroundWindow.Application,
            context.GetExtension<ReadElementState>() ?? ElementState.Read,
            run.MissedUiPathActivity);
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
        var end = FailureTypes.Of(exception) is null ? RunEnd.BusinessException : RunEnd.Failure;
        CurrentRun.Of(context).Run.EndAsync(end).GetAwaiter().GetResult();
    }

    // A variable set after the UiPath Robot started is only in the registry.
    private static string? ReadSetting(string name) =>
        Environment.GetEnvironmentVariable(name)
        ?? Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User)
        ?? Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Machine);
}
