using System.Activities;
using System.Activities.Expressions;
using System.Activities.Statements;
using System.Collections;
using System.Linq.Expressions;
using System.Text.Json;
using NSubstitute;
using Reparo.UiPathBridge.Core;
using UiPath.UIAutomationNext.Exceptions;

namespace Reparo.UiPathBridge.Activities.Tests;

public class ControlFlowTests
{
    private const string FailingCheck = "check 105 toner";

    private static readonly string[] UpToTheFailure =
    {
        "list", "open 104", "check 104 paper", "check 104 toner", "approve 104", "open 105", "check 105 paper", FailingCheck,
    };

    private readonly IRecoveryClient reparo = Substitute.For<IRecoveryClient>();
    private readonly List<string> performed = new();
    private readonly List<string> logged = new();
    private readonly NodeNotFoundException failure = new();
    private readonly Variable<List<string>> requests = new("requests", _ => new List<string> { "104", "105", "106" });
    private readonly Variable<string> request = new("request");
    private readonly Variable<List<string>> lines = new("lines", _ => new List<string> { "paper", "toner" });
    private readonly Variable<string> line = new("line");
    private readonly ReparoActivity opening;
    private readonly ReparoActivity review;
    private readonly ReparoProcess process;
    private readonly Dictionary<object, string> idRefs = new();
    private string? failsOnce;

    public ControlFlowTests()
    {
        var list = TaskDoing("ReparoTask_1", _ => "list");
        var eachLine = new ReparoForEach
        {
            DisplayName = "Each line",
            Over = new InArgument<IList>(new Written<IList>("lines")),
            Item = new InArgument<object>((Activity<object>)new Written<object>("line")),
            Body = { TaskDoing("ReparoTask_3", context => "check " + request.Get(context) + " " + line.Get(context)) },
        };
        var overBudget = new ReparoIf
        {
            DisplayName = "Over budget?",
            Condition = new InArgument<bool>(new LambdaValue<bool>(context => request.Get(context) == "106")),
            Then = { TaskDoing("ReparoTask_4", context => "escalate " + request.Get(context)) },
            Else = { TaskDoing("ReparoTask_5", context => "approve " + request.Get(context)) },
        };
        opening = new ReparoActivity { Body = { list } };
        review = new ReparoActivity { Body = { TaskDoing("ReparoTask_2", context => "open " + request.Get(context)), eachLine, overBudget } };
        var eachRequest = new ReparoForEach
        {
            DisplayName = "Each request",
            Over = new InArgument<IList>(new Written<IList>("requests")),
            Item = new InArgument<object>((Activity<object>)new Written<object>(" request ")),
            Body = { review },
        };
        idRefs[eachRequest] = "ReparoForEach_1";
        idRefs[eachLine] = "ReparoForEach_2";
        idRefs[overBudget] = "ReparoIf_1";
        process = new ReparoProcess { Variables = { requests, request, lines, line }, Body = { opening, eachRequest } };
    }

    [Fact]
    public void ARunTakesEachPassOfEachLoopAndTheArmEachConditionPicks()
    {
        RunProcess();

        Assert.Equal(
            UpToTheFailure.Append("approve 105").Concat(new[] { "open 106", "check 106 paper", "check 106 toner", "escalate 106" }),
            performed);
    }

    [Fact]
    public void EachPassReadsTheListAgain()
    {
        review.Body.Insert(0, new ReparoTask { Body = new Change<List<string>>(requests, old => old.Contains("107") ? old : new List<string>(old) { "107" }) });

        RunProcess();

        Assert.Contains("open 107", performed);
    }

    public static TheoryData<string, int[], string[]> Continuations => new()
    {
        { "Main-ReparoTask_3", new[] { 1, 0 }, new[] { "check 105 paper", FailingCheck, "approve 105", "open 106", "check 106 paper", "check 106 toner", "escalate 106" } },
        { "Main-ReparoTask_2", new[] { 2 }, new[] { "open 106", "check 106 paper", "check 106 toner", "escalate 106" } },
        { "Main-ReparoTask_1", Array.Empty<int>(), UpToTheFailure.Append("approve 105").Concat(new[] { "open 106", "check 106 paper", "check 106 toner", "escalate 106" }).ToArray() },
    };

    [Theory]
    [MemberData(nameof(Continuations))]
    public void TheRunGoesOnAtTheTaskAndPassesReparoNames(string taskId, int[] passes, string[] afterTheFailure)
    {
        failsOnce = FailingCheck;
        ReparoContinuesAt(taskId, passes);

        RunProcess();

        Assert.Equal(UpToTheFailure.Concat(afterTheFailure), performed);
        reparo.Received(1).ReportAsync("recovery-1", true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void ReparosArmWinsOverTheConditionWithAWarning()
    {
        failsOnce = FailingCheck;
        ReparoContinuesAt("Main-ReparoTask_4", 1);

        RunProcess();

        Assert.Equal(new[] { "escalate 105", "open 106" }, performed.Skip(UpToTheFailure.Length).Take(2));
        Assert.Contains($"[Reparo.run] Reparo's Continuation takes the Then arm of 'Over budget?', which its condition doesn't pick (case_id={CompiledWorkflow.JobKey})", logged);
    }

    [Fact]
    public void AUiPathScopeBeforeTheTargetDoesntRunAgain()
    {
        process.Body[0] = new Sequence { Activities = { new Do(() => performed.Add("open the app")), opening } };
        failsOnce = FailingCheck;
        ReparoContinuesAt("Main-ReparoTask_2", 2);

        RunProcess();

        Assert.Single(performed, "open the app");
        Assert.Equal("open 106", performed.SkipWhile(done => done != FailingCheck).ElementAt(1));
    }

    [Fact]
    public void WhenReparoFinishesTheProcessInsideTheLoopsNoTaskRuns()
    {
        failsOnce = FailingCheck;
        reparo.RecoverAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(
            new RecoveryEnd(RecoveryEnding.Recovered, new Done("recovery-1", ProcessFinished: true, null, Array.Empty<int>(), new Dictionary<string, JsonElement>())));

        RunProcess();

        Assert.Equal(UpToTheFailure, performed);
        reparo.Received(1).ReportAsync("recovery-1", true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void AForEachOverAnEmptyListRunsNoPass()
    {
        requests.Default = new LambdaValue<List<string>>(_ => new List<string>());

        RunProcess();

        Assert.Equal(new[] { "list" }, performed);
    }

    [Theory]
    [InlineData("requestList", "Reparo For Each 'Each request' needs one of the Variables in Over and in Item, and has 'requestList' and 'request'.")]
    [InlineData("request", "Reparo For Each 'Each request' goes over 'request', which is not a list.")]
    public void AForEachOverAnythingButAListVariableIsAProcessBug(string over, string reason)
    {
        var loop = (ReparoForEach)process.Body[1];
        loop.Over = new InArgument<IList>(new Written<IList>(over));

        var bug = Assert.Throws<ProcessBugException>(RunProcess);

        Assert.Equal(reason, bug.Reason);
    }

    private ReparoTask TaskDoing(string idRef, Expression<Func<ActivityContext, string>> what)
    {
        var block = new ReparoTask { Body = new Perform(what, Did) };
        idRefs[block] = idRef;
        return block;
    }

    private void Did(string what)
    {
        performed.Add(what);
        if (what == failsOnce)
        {
            failsOnce = null;
            throw failure;
        }
    }

    private void ReparoContinuesAt(string taskId, params int[] passes) =>
        reparo.RecoverAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(
            new RecoveryEnd(RecoveryEnding.Recovered, new Done("recovery-1", ProcessFinished: false, taskId, passes, new Dictionary<string, JsonElement>())));

    private void RunProcess() => CompiledWorkflow.Run(process, idRefs: idRefs, reparo: reparo, logged: logged);
}
