using System.Text.Json;

using static Reparo.UiPathBridge.Core.Tests.ReviewProcess;

namespace Reparo.UiPathBridge.Core.Tests;

public class ContinuationTests
{
    private static readonly Failure ElementMissing = new(FailureKind.UiFailure, new(ErrorCode.UiElementTimeout, "The UI element this Event acts on was not found (NodeNotFoundException)."));

    private readonly ScriptedReparo reparo = new();
    private readonly List<string> logged = new();
    private readonly Run run;

    public ContinuationTests() =>
        run = new(Definition, "1", new(ModelFormat.Compact, new WorkflowFile(@"C:\project", "Main.xaml")), reparo, _ => new Modalities(), (level, message) => logged.Add($"{level} {message}"));

    public static TheoryData<RecoveryEnd, string[]> Targets => new()
    {
        { Recovered(OpenList), new[] { $"{Process} arm 0", "Main-ReparoActivity_1 arm 0", $"run {OpenList}" } },
        { Recovered(CheckLine, 1, 0), new[] { $"run {CheckLine}" } },
        { Recovered(CheckLine, 1, 1), new[] { $"{Lines} pass 1", $"run {CheckLine}" } },
        { Recovered(OpenRequest, 2), new[] { $"{Requests} pass 2", $"{Review} arm 0", $"run {OpenRequest}" } },
        { Recovered(OpenRequest, 0), new[] { $"{Requests} pass 0", $"{Review} arm 0", $"run {OpenRequest}" } },
        { Recovered(CheckLine, 0, 1), new[] { $"{Requests} pass 0", $"{Review} arm 0", $"{Lines} pass 1", $"run {CheckLine}" } },
        { Recovered(Approve, 1), new[] { $"{Review} arm 0", $"{OverBudget} arm 1", $"run {Approve}" } },
    };

    [Theory]
    [MemberData(nameof(Targets))]
    public async Task TheRunGoesOnAtTheEventAndPassesReparoNames(RecoveryEnd answer, string[] way)
    {
        reparo.Answer = answer;

        await FailAsync(CheckLine, requestPass: 1, linePass: 0);

        Assert.Equal(way, WayToTheTarget(CheckLine));
    }

    [Fact]
    public async Task OnlyTheTargetRunsAndThenTheRunGoesOnAsUsual()
    {
        reparo.Answer = Recovered(Approve, 1);
        await FailAsync(CheckLine, requestPass: 1, linePass: 0);

        WayToTheTarget(CheckLine);

        Assert.Equal(NextStep.RunNextChild, run.StepFor(Approve));
        Assert.Equal(NextStep.RunNextChild, run.StepFor(OverBudget));
    }

    [Fact]
    public async Task EachLoopsItemIsBoundAgainFromItsList()
    {
        reparo.Answer = new(RecoveryEnding.Recovered, new Done("recovery-1", ProcessFinished: false, CheckLine, new[] { 2, 1 }, new Dictionary<string, JsonElement>
        {
            ["lines"] = JsonDocument.Parse(@"[""paper"", ""ink"", ""pens""]").RootElement,
        }));

        await FailAsync(CheckLine, requestPass: 1, linePass: 0);

        Assert.Equal("106", run.ResumeVariables["request"]);
        Assert.Equal("ink", run.ResumeVariables["line"]);
    }

    [Fact]
    public async Task ReparosArmWinsOverTheConditionWithAWarning()
    {
        reparo.Answer = Recovered(Escalate, 1);
        await FailAsync(Approve, requestPass: 1);

        Assert.Equal(new[] { $"{OverBudget} arm 0", $"run {Escalate}" }, WayToTheTarget(Approve, (OverBudget, 1)));
        Assert.Contains("Warning [Reparo.run] Reparo's Continuation takes the Then arm of 'Over budget?', which its condition doesn't pick (case_id=1)", logged);
    }

    [Fact]
    public async Task NoWarningWhenTheConditionPicksReparosArm()
    {
        reparo.Answer = Recovered(Escalate, 1);
        await FailAsync(Approve, requestPass: 1);

        WayToTheTarget(Approve, (OverBudget, 0));

        Assert.DoesNotContain(logged, line => line.StartsWith("Warning [Reparo.run]", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReparoSeesEachEventNamedWithItsLoopPasses()
    {
        run.EnterPass(Requests, 1);
        run.EnterEvent(OpenRequest);
        run.CloseEvent(OpenRequest, DateTimeOffset.UnixEpoch);

        await FailAsync(CheckLine, requestPass: 1, linePass: 0);

        var payload = JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement;
        Assert.Equal("Open the request #1", Assert.Single(payload.GetProperty("ui_log").EnumerateArray()).GetProperty("event_name").GetString());
        Assert.Equal("Check the line #1#0", payload.GetProperty("errored_act").GetProperty("event_name").GetString());
    }

    public static TheoryData<RecoveryEnd, string> Rejected => new()
    {
        { Recovered(CheckLine, 1), "it gives 1 loop passes for an Event inside 2 loops" },
        { Recovered(CheckLine, 3, 0), "it names pass 3 of loop 'Each request', but requests has 3 items" },
        { Recovered(CheckLine, 1, 2), "it names pass 2 of loop 'Each line', but lines has 2 items" },
        { Recovered(CheckLine, -1, 0), "it names pass -1 of loop 'Each request'" },
        { Recovered(Lines, 1), "it names an Event this Process doesn't have" },
    };

    [Theory]
    [MemberData(nameof(Rejected))]
    public async Task AnAnswerTheProcessCantFollowIsRejected(RecoveryEnd answer, string reason)
    {
        reparo.Answer = answer;

        await FailAsync(CheckLine, requestPass: 1, linePass: 0);
        await run.EndAsync(RunEnd.Failure);

        Assert.Equal(NextStep.RunNextChild, run.StepFor(CheckLine));
        Assert.Contains($"Warning [Reparo.recovery] Reparo's Continuation can't be followed: {reason} (case_id=1, activity_id={Review}, event_id={CheckLine}, loop_iteration=[1,0])", logged);
        Assert.Contains("Error [Reparo.run] The run ended: continuation_rejected after Recovery recovery-1 (case_id=1)", logged);
    }

    private static RecoveryEnd Recovered(string eventId, params int[] passes) =>
        new(RecoveryEnding.Recovered, new Done("recovery-1", ProcessFinished: false, eventId, passes, new Dictionary<string, JsonElement>()));

    private async Task FailAsync(string eventId, int requestPass, int? linePass = null)
    {
        run.EnterPass(Requests, requestPass);
        if (linePass is { } pass)
        {
            run.EnterPass(Lines, pass);
        }

        run.EnterEvent(
            eventId,
            new VariableState("requests", typeof(List<string>), new List<string> { "104", "105", "106" }),
            new VariableState("request", typeof(string), "105"),
            new VariableState("lines", typeof(List<string>), new List<string> { "paper", "toner" }),
            new VariableState("line", typeof(string), "paper"));
        await run.RecoveryOf(eventId, ElementMissing, application: null)!(default);
    }

    // Asks Run what to do next, as the blocks do: each block on the way up from the failed Event completes, until one
    // turns down towards the target.
    private List<string> WayToTheTarget(string failed, (string Id, int Arm)? picked = null)
    {
        var chain = Definition.PathTo(failed)!.Select(enclosing => enclosing.Block).Append(Definition.Blocks.Single(block => block.Id == failed)).ToList();
        var level = chain.Count - 1;
        var step = StepFor(chain[level]);
        while (step.Kind == StepKind.SkipRest && level > 0)
        {
            Leave(chain[level]);
            level--;
            step = StepFor(chain[level]);
        }

        var way = new List<string>();
        var block = chain[level];
        while (step.Kind == StepKind.Enter)
        {
            if (block.Shape.IsLoop())
            {
                run.EnterPass(block.Id, step.Pass);
                way.Add($"{block.Id} pass {step.Pass}");
            }
            else
            {
                way.Add($"{block.Id} arm {step.Arm}");
            }

            block = block.Arms[step.Arm].Blocks.Single(child => child.Id == step.TargetEventId || child.PathTo(step.TargetEventId!) is not null);
            step = StepFor(block);
        }

        way.Add($"{(step.Kind == StepKind.RunFromStart ? "run" : step.Kind.ToString())} {block.Id}");
        return way;

        NextStep StepFor(BlockDefinition block) => run.StepFor(block.Id, block.Id == picked?.Id ? picked.Value.Arm : null);
    }

    private void Leave(BlockDefinition block)
    {
        if (block.Shape.IsLoop())
        {
            run.LeaveLoop(block.Id);
        }
    }
}
