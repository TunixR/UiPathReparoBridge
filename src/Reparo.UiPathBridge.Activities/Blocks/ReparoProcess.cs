using System.Activities;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Security;
using Reparo.UiPathBridge.Core;
using Reparo.UiPathBridge.Core.Vision;
using UiPath.Robot.Activities.Api;
using TraceEventType = System.Diagnostics.TraceEventType;

namespace Reparo.UiPathBridge.Activities;

[Designer(typeof(ReparoProcessDesigner))]
[DisplayName("Reparo Process")]
// The panel lists ReparoProcessFactory in its place.
[Browsable(false)]
public sealed class ReparoProcess : ReparoContainer
{
    private readonly Variable<Settings?> settings = new();
    private readonly Variable<string?> caseId = new();
    private readonly CredentialAsset credentialAsset = new();
    private Activity? root;

    [Browsable(false)]
    public Collection<Variable> Variables { get; } = new();

    [Category("Reparo")]
    [Description("What tells one run's failures from another's, such as an invoice number. Blank: the case id of the run that invokes this file, or the job's Key.")]
    public Activity<string>? CaseId { get; set; }

    protected override void CacheMetadata(NativeActivityMetadata metadata)
    {
        base.CacheMetadata(metadata);
        root = metadata.Environment.Root;
        metadata.AddImplementationVariable(settings);
        metadata.AddImplementationVariable(caseId);
        credentialAsset.Declare(metadata);
        metadata.AddDefaultExtensionProvider(() => new UiTracker());
    }

    protected override void Execute(NativeActivityContext context)
    {
        var runtime = context.GetExtension<IExecutorRuntime>();
        var readVariable = context.GetExtension<ReadVariable>() ?? ReadVariable;
        settings.Set(context, Settings.Read(readVariable.Invoke, ReadTab, Log(runtime)));
        if (CaseId is null)
        {
            ReadRobotKey(context);
        }
        else
        {
            context.ScheduleActivity(CaseId, CaseIdGiven, CaseIdFaulted);
        }

        string? ReadTab(string key) => runtime.Settings.TryGetValue<string>(key, out var value) ? value : null;
    }

    private protected override void Completing(NativeActivityContext context)
    {
        var run = CurrentRun.Of(context).Run;
        WaitFor(context, _ => run.EndAsync(RunEnd.ReachedEnd));
    }

    private protected override void ChildFaulted(NativeActivityFaultContext context, Exception exception, ActivityInstance child)
    {
        FailureTypes.MarkEscaped(exception, context.GetExtension<IExecutorRuntime>().RunningJobInformation.WorkflowFilePath);

        // Catching the exception to wait without blocking would replace the failed activity in the UiPath Robot's error
        // trace with this one.
        var end = FailureTypes.Of(exception) is null ? RunEnd.BusinessException : RunEnd.Failure;
        CurrentRun.Of(context).Run.EndAsync(end).GetAwaiter().GetResult();
    }

    // The run ends as Cancel returns, and the UiPath Robot may end the Executor right after, so Reparo hears first.
    private protected override void Canceled(NativeActivityContext context)
    {
        CurrentRun.Of(context).Run.EndAsync(RunEnd.Killed).GetAwaiter().GetResult();
        context.MarkCanceled();
    }

    // A variable set after the UiPath Robot started is only in the registry.
    private static string? ReadVariable(string name) =>
        Environment.GetEnvironmentVariable(name)
        ?? Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User)
        ?? Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Machine);

    private static IRecoveryClient Connect(NativeActivityContext context, Settings settings, SecureString robotKey) =>
        context.GetExtension<ConnectReparo>() is { } connect ? connect(settings, robotKey) : settings.Client(robotKey);

    private static Action<TraceEventType, string> Log(IExecutorRuntime runtime) =>
        (level, message) => runtime.LogMessage(new() { EventType = level, Message = message });

    // Called also after RobotKeyUnreadable, when Get Credential faulted, and the run starts only here: it can't start
    // while Get Credential is still a child.
    private void RobotKeyRead(NativeActivityContext context, ActivityInstance getCredential)
    {
        if (context.IsCancellationRequested)
        {
            return;
        }

        var robotKey = getCredential.State == ActivityInstanceState.Closed ? credentialAsset.Password(context) : null;
        Start(context, robotKey is null ? null : Connect(context, settings.Get(context)!, robotKey));
    }

    private void RobotKeyUnreadable(NativeActivityFaultContext context, Exception exception, ActivityInstance _)
    {
        context.HandleFault();
        Settings.UnreadableAsset(Log(context.GetExtension<IExecutorRuntime>()), $"Get Credential failed ({exception.GetType().Name})");
    }

    private void CaseIdGiven(NativeActivityContext context, ActivityInstance evaluation, string? given)
    {
        if (context.IsCancellationRequested)
        {
            return;
        }

        caseId.Set(context, given);
        ReadRobotKey(context);
    }

    private void CaseIdFaulted(NativeActivityFaultContext context, Exception exception, ActivityInstance evaluation) =>
        NewRun(context, null).Run.EndAsync(RunEnd.Failure).GetAwaiter().GetResult();

    private void ReadRobotKey(NativeActivityContext context)
    {
        var read = settings.Get(context);
        switch (read?.RobotKey)
        {
            case RobotKeyFromVariable variable:
                Start(context, Connect(context, read, variable.Key));
                break;
            case RobotKeyAsset asset when credentialAsset.CanRead:
                credentialAsset.Read(context, asset, RobotKeyRead, RobotKeyUnreadable);
                break;
            case RobotKeyAsset:
                Settings.UnreadableAsset(Log(context.GetExtension<IExecutorRuntime>()), "the project has no UiPath.System.Activities");
                Start(context, null);
                break;
            default:
                Start(context, null);
                break;
        }
    }

    private void Start(NativeActivityContext context, IRecoveryClient? reparo)
    {
        var (run, ids) = NewRun(context, reparo);
        OuterCaseId.Share(context, run.CaseId);
        var variables = new ProcessVariables(context, Variables);
        run.Start(variables.Read());
        context.Properties.Add(nameof(CurrentRun), new CurrentRun(run, ids, variables));
        context.GetExtension<UiTracker>().Follow(
            root!,
            context.GetExtension<ForegroundApplication>() ?? ForegroundWindow.Application,
            context.GetExtension<ReadElementState>() ?? ElementState.Read,
            run.MissedUiPathActivity);
        base.Execute(context);
    }

    private (Run Run, BlockIds Ids) NewRun(NativeActivityContext context, IRecoveryClient? reparo)
    {
        var runtime = context.GetExtension<IExecutorRuntime>();
        var read = settings.Get(context);
        var job = runtime.RunningJobInformation;
        var file = new WorkflowFile(job.ProjectDirectory, job.WorkflowFilePath);
        var ids = new BlockIds(root!, file);
        var typeMethod = read?.TypeMethod ?? TypeMethod.Keys;
        var startModalities = context.GetExtension<StartModalities>() ?? (modalityLog => new Modalities(new VisionModality(typeMethod, modalityLog)));
        var modelExport = new ModelExport(read?.ModelFormat ?? ModelFormat.Xaml, file);
        var given = caseId.Get(context);
        var id = string.IsNullOrWhiteSpace(given) ? OuterCaseId.Of(context) ?? job.JobId.ToString() : given;
        return (new Run(BlockTree.DefinitionOf(this, ids), id, modelExport, reparo, startModalities, Log(runtime), ShouldStop.Of(context)), ids);
    }
}

internal delegate string? ReadVariable(string name);

internal delegate IRecoveryClient ConnectReparo(Settings settings, SecureString robotKey);
