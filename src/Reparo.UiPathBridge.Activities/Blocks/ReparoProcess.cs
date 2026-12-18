using System.Activities;
using System.Collections.ObjectModel;
using System.Security;
using Reparo.UiPathBridge.Core;
using Reparo.UiPathBridge.Core.Vision;
using UiPath.Robot.Activities.Api;
using TraceEventType = System.Diagnostics.TraceEventType;

namespace Reparo.UiPathBridge.Activities;

public sealed class ReparoProcess : ReparoContainer
{
    private readonly Variable<Settings?> settings = new();
    private readonly Variable<IRecoveryClient?> client = new();
    private readonly CredentialAsset credentialAsset = new();
    private Activity? root;

    public Collection<Variable> Variables { get; } = new();

    public Activity<string>? CaseId { get; set; }

    protected override void CacheMetadata(NativeActivityMetadata metadata)
    {
        base.CacheMetadata(metadata);
        root = metadata.Environment.Root;
        metadata.AddImplementationVariable(settings);
        metadata.AddImplementationVariable(client);
        credentialAsset.Declare(metadata);
        metadata.AddDefaultExtensionProvider(() => new UiTracker());
    }

    protected override void Execute(NativeActivityContext context)
    {
        var runtime = context.GetExtension<IExecutorRuntime>();
        var readVariable = context.GetExtension<ReadVariable>() ?? ReadVariable;
        var read = Settings.Read(readVariable.Invoke, ReadTab, Log(runtime));
        switch (read?.RobotKey)
        {
            case RobotKeyFromVariable variable:
                Start(context, read, Connect(context, read, variable.Key));
                break;
            case RobotKeyAsset asset when credentialAsset.CanRead:
                settings.Set(context, read);
                credentialAsset.Read(context, asset, RobotKeyRead, RobotKeyUnreadable);
                break;
            case RobotKeyAsset:
                Settings.UnreadableAsset(Log(runtime), "the project has no UiPath.System.Activities");
                Start(context, read, null);
                break;
            default:
                Start(context, read, null);
                break;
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
        // Catching the exception to wait without blocking would replace the failed activity in the UiPath Robot's error
        // trace with this one.
        var end = FailureTypes.Of(exception) is null ? RunEnd.BusinessException : RunEnd.Failure;
        CurrentRun.Of(context).Run.EndAsync(end).GetAwaiter().GetResult();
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

        var read = settings.Get(context)!;
        var robotKey = getCredential.State == ActivityInstanceState.Closed ? credentialAsset.Password(context) : null;
        Start(context, read, robotKey is null ? null : Connect(context, read, robotKey));
    }

    private void RobotKeyUnreadable(NativeActivityFaultContext context, Exception exception, ActivityInstance _)
    {
        context.HandleFault();
        Settings.UnreadableAsset(Log(context.GetExtension<IExecutorRuntime>()), $"Get Credential failed ({exception.GetType().Name})");
    }

    private void Start(NativeActivityContext context, Settings? read, IRecoveryClient? reparo)
    {
        settings.Set(context, read);
        client.Set(context, reparo);
        if (CaseId is null)
        {
            Begin(context, null);
        }
        else
        {
            context.ScheduleActivity(CaseId, CaseIdGiven, CaseIdFaulted);
        }
    }

    private void CaseIdGiven(NativeActivityContext context, ActivityInstance evaluation, string? caseId)
    {
        if (context.IsCancellationRequested)
        {
            return;
        }

        Begin(context, caseId);
    }

    private void CaseIdFaulted(NativeActivityFaultContext context, Exception exception, ActivityInstance evaluation) =>
        NewRun(context, null).Run.EndAsync(RunEnd.Failure).GetAwaiter().GetResult();

    private void Begin(NativeActivityContext context, string? caseId)
    {
        var (run, ids) = NewRun(context, caseId);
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

    private (Run Run, BlockIds Ids) NewRun(NativeActivityContext context, string? caseId)
    {
        var runtime = context.GetExtension<IExecutorRuntime>();
        var read = settings.Get(context);
        var job = runtime.RunningJobInformation;
        var file = new WorkflowFile(job.ProjectDirectory, job.WorkflowFilePath);
        var ids = new BlockIds(root!, file);
        var typeMethod = read?.TypeMethod ?? TypeMethod.Keys;
        var startModalities = context.GetExtension<StartModalities>() ?? (modalityLog => new Modalities(new VisionModality(typeMethod, modalityLog)));
        var modelExport = new ModelExport(read?.ModelFormat ?? ModelFormat.Xaml, file);
        caseId = string.IsNullOrWhiteSpace(caseId) ? job.JobId.ToString() : caseId;
        return (new Run(BlockTree.DefinitionOf(this, ids), caseId, modelExport, client.Get(context), startModalities, Log(runtime)), ids);
    }
}

internal delegate string? ReadVariable(string name);

internal delegate IRecoveryClient ConnectReparo(Settings settings, SecureString robotKey);
