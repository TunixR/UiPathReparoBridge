using System.Activities;
using System.Activities.Statements;
using System.Text.Json;
using System.Xml.Linq;
using NSubstitute;
using Reparo.UiPathBridge.Core;
using UiPath.Core.Activities;
using UiPath.UIAutomationNext.Exceptions;

namespace Reparo.UiPathBridge.Activities.Tests;

public class SubprocessTests
{
    private const string SignIn = @"Shared\SignIn.xaml";
    private const string EnterPin = @"Shared\EnterPin.xaml";

    private readonly IRecoveryClient reparo = Substitute.For<IRecoveryClient>();
    private readonly List<JsonElement> payloads = new();
    private readonly List<string> logged = new();
    private readonly List<string> performed = new();
    private readonly Dictionary<string, Func<Activity>> files = new();
    private readonly NodeNotFoundException failure = new();

    [Fact]
    public void AContinuationToAFileWithoutAProcessRunsTheWholeFileAgain()
    {
        ReparoAnswers(Recovered("Main-ReparoSubprocess_1"));
        files[SignIn] = () => new Sequence { Activities = { new Do(() => performed.Add("open")), new Do(FailOnce) } };

        RunMain(Subprocess(SignIn));

        Assert.Equal(new[] { "open", "fail", "open", "fail", "main goes on" }, performed);
        var failed = Assert.Single(payloads).GetProperty("errored_act");
        Assert.Equal(
            ("Main-ReparoSubprocess_1", "invoke_workflow_file", SignIn),
            (failed.GetProperty("task_id").GetString(), failed.GetProperty("action_type").GetString(), failed.GetProperty("input").GetString()));
        var call = Assert.Single(XElement.Parse(payloads[0].GetProperty("model").GetString()!).Descendants(), element => element.Name.LocalName == "callActivity");
        Assert.Equal(("Main-ReparoSubprocess_1", "Shared_x002F_SignIn"), ((string)call.Attribute("id")!, (string)call.Attribute("calledElement")!));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFileWithItsOwnProcessHasItsOwnRecoveryAndReportUnderTheOuterCaseId(bool isolated)
    {
        ReparoAnswers(Finished);
        files[SignIn] = () => ProcessThat("Sign in", FailOnce);

        RunMain(Subprocess(SignIn, instrumented: true, isolated), caseId: "INV-42");

        var payload = Assert.Single(payloads);
        Assert.Equal("Sign in", payload.GetProperty("process_name").GetString());
        Assert.Equal("INV-42", payload.GetProperty("errored_act").GetProperty("case_id").GetString());
        Assert.Empty(payload.GetProperty("ui_log").EnumerateArray());
        reparo.Received(1).ReportAsync("recovery-1", true, Arg.Any<CancellationToken>());
        Assert.Equal(
            new[] { "[Reparo.run] The run ended: completed after Recovery recovery-1 (case_id=INV-42)", "[Reparo.run] The run ended: completed (case_id=INV-42)" },
            OutcomeLines);
        Assert.Contains("main goes on", performed);
    }

    [Fact]
    public void AFilesOwnCaseIdWinsOverTheOneItInheritsThereAndInTheFilesItInvokes()
    {
        files[SignIn] = () => new ReparoProcess { CaseId = new Gives<string>(() => "PIN-7"), Body = { new ReparoActivity { Body = { Subprocess(EnterPin, instrumented: true) } } } };
        files[EnterPin] = () => ProcessThat("Enter the PIN", () => { });

        RunMain(Subprocess(SignIn, instrumented: true), caseId: "INV-42");

        Assert.Equal(
            new[] { "PIN-7", "PIN-7", "INV-42" }.Select(caseId => $"[Reparo.run] The run ended: completed (case_id={caseId})"),
            OutcomeLines);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AFailureThatEscapesAFilesOwnRunIsNeverHandedOverAgain(bool isolated, bool throughAFileWithoutAProcess)
    {
        ReparoAnswers(NotRecovered);
        files[SignIn] = () => throughAFileWithoutAProcess ? InvokeWorkflowFile.Of(EnterPin, isolated) : ProcessThat("Sign in", () => throw failure);
        files[EnterPin] = () => ProcessThat("Enter the PIN", () => throw failure);

        Assert.NotNull(Record.Exception(() => RunMain(Subprocess(SignIn, isolated: isolated))));

        Assert.NotEqual("Main", Assert.Single(payloads).GetProperty("process_name").GetString());
        reparo.ReceivedWithAnyArgs(1).ReportAsync(default!, default, default);
    }

    [Fact]
    public void TheMainRunLogsThatInstrumentedDoesNotMatchTheFile()
    {
        ReparoAnswers(NotRecovered);
        files[SignIn] = () => ProcessThat("Sign in", () => throw failure);

        Assert.Same(failure, Record.Exception(() => RunMain(Subprocess(SignIn))));

        Assert.Single(logged, line => line.StartsWith("[Reparo.recovery] The file Subprocess 'Sign in to the bank' invokes has a Reparo Process, but the Subprocess isn't Instrumented", StringComparison.Ordinal));
    }

    [Fact]
    public void AFailureInAnIsolatedFileWithoutAProcessIsNotHandedOver()
    {
        files[SignIn] = () => new Do(() => throw failure);

        Assert.NotNull(Record.Exception(() => RunMain(Subprocess(SignIn, isolated: true))));

        reparo.DidNotReceiveWithAnyArgs().RecoverAsync(default!, default!, default!, default, default);
        Assert.Single(logged, line => line.StartsWith("[Reparo.recovery] Not handed to Reparo: an Isolated invoke hides", StringComparison.Ordinal));
    }

    private IEnumerable<string> OutcomeLines => logged.Where(line => line.StartsWith("[Reparo.run] The run ended", StringComparison.Ordinal));

    private static RecoveryEnd NotRecovered => new(RecoveryEnding.Failed, DoneWith(finished: false, null));

    private static RecoveryEnd Finished => new(RecoveryEnding.Recovered, DoneWith(finished: true, null));

    private static RecoveryEnd Recovered(string taskId) => new(RecoveryEnding.Recovered, DoneWith(finished: false, taskId));

    private static Done DoneWith(bool finished, string? taskId) => new("recovery-1", finished, taskId, Array.Empty<int>(), new Dictionary<string, JsonElement>());

    private static ReparoSubprocess Subprocess(string file, bool instrumented = false, bool isolated = false) =>
        new() { DisplayName = "Sign in to the bank", Instrumented = instrumented, Body = InvokeWorkflowFile.Of(file, isolated) };

    private static ReparoProcess ProcessThat(string name, Action does) =>
        new() { DisplayName = name, Body = { new ReparoActivity { Body = { new ReparoTask { Body = new Do(does) } } } } };

    private void ReparoAnswers(RecoveryEnd end) => reparo.RecoverAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(call =>
    {
        payloads.Add(JsonDocument.Parse(call.ArgAt<string>(0)).RootElement);
        return end;
    });

    private void RunMain(ReparoSubprocess subprocess, string? caseId = null)
    {
        var process = new ReparoProcess
        {
            DisplayName = "Main",
            CaseId = caseId is null ? null : new Gives<string>(() => caseId),
            Body = { new ReparoActivity { Body = { new ReparoTask { Body = new Do(() => { }) }, subprocess, new ReparoTask { Body = new Do(() => performed.Add("main goes on")) } } } },
        };
        CompiledWorkflow.Run(process, idRefs: new() { [subprocess] = "ReparoSubprocess_1" }, reparo: reparo, logged: logged, invokes: RunFile);
    }

    private void RunFile(string file, Dictionary<string, object> fromTheInvoker) =>
        CompiledWorkflow.Run(files[file](), file, reparo: reparo, logged: logged, job: new WorkflowRuntime { FromTheInvoker = fromTheInvoker }, invokes: RunFile);

    private void FailOnce()
    {
        performed.Add("fail");
        if (performed.Count(done => done == "fail") == 1)
        {
            throw failure;
        }
    }
}
