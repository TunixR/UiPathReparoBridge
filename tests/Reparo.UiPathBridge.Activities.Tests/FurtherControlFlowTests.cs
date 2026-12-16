using System.Activities;
using System.Activities.Expressions;
using System.Activities.Statements;
using System.Linq.Expressions;
using System.Text.Json;
using NSubstitute;
using Reparo.UiPathBridge.Core;
using UiPath.UIAutomationNext.Exceptions;

namespace Reparo.UiPathBridge.Activities.Tests;

public class FurtherControlFlowTests
{
    private static readonly string[] EveryPass =
    {
        "open 1", "approve 1", "close the card", "open 2", "close the card", "open 3", "approve 3", "close the card", "open 4", "approve 4", "close the card", "close",
    };

    private readonly IRecoveryClient reparo = Substitute.For<IRecoveryClient>();
    private readonly List<string> performed = new();
    private readonly List<string> logged = new();
    private readonly Variable<int> count = new("count");
    private readonly Variable<int> last = new("last", 5);
    private readonly ReparoWhile requestsLeft;
    private readonly ReparoProcess process;
    private readonly Dictionary<object, string> idRefs = new();
    private string? failsOnce;

    // Request 2 is skipped by a Continue, and the loop is left by a Break after request 4, though the condition would
    // also take request 5. The Break sits in a card, which closes as it does without the Bridge.
    public FurtherControlFlowTests()
    {
        var open = EventDoing("ReparoEvent_1", new Change<int>(count, value => value + 1), context => "open " + count.Get(context));
        var alreadyDone = new ReparoIf
        {
            Condition = new InArgument<bool>(new LambdaValue<bool>(context => count.Get(context) == 2)),
            Then = { new ReparoContinue() },
        };
        var lastOne = new ReparoIf
        {
            Condition = new InArgument<bool>(new LambdaValue<bool>(context => count.Get(context) == 4)),
            Then = { new ReparoBreak() },
        };
        requestsLeft = new ReparoWhile
        {
            DisplayName = "Requests left?",
            Condition = new LambdaValue<bool>(context => count.Get(context) < last.Get(context)),
            Body =
            {
                new Card(performed)
                {
                    Body = new() { Handler = new ReparoActivity { Body = { open, alreadyDone, EventDoing("ReparoEvent_2", null, context => "approve " + count.Get(context)), lastOne } } },
                },
            },
        };
        idRefs[requestsLeft] = "ReparoWhile_1";
        process = new ReparoProcess
        {
            Variables = { count, last },
            Body = { requestsLeft, new ReparoActivity { Body = { EventDoing("ReparoEvent_3", null, _ => "close") } } },
        };
    }

    [Fact]
    public void AWhileTakesPassesWhileItsConditionHoldsAndContinueAndBreakLeaveAPassOrTheLoopEarly()
    {
        RunProcess();

        Assert.Equal(EveryPass, performed);
        Assert.DoesNotContain("cancel the card", performed);
    }

    [Theory]
    [InlineData(true, new[] { "close" })]
    [InlineData(false, new[] { "open 1", "approve 1", "close the card", "close" })]
    public void AWhileChecksBeforeEachPassAndADoWhileAfterIt(bool checkFirst, string[] expected)
    {
        last.Default = 0;
        requestsLeft.CheckFirst = checkFirst;

        RunProcess();

        Assert.Equal(expected, performed);
    }

    [Fact]
    public void ReparosPassWinsOverTheConditionWithAWarning()
    {
        failsOnce = "approve 3";
        reparo.RecoverAsync(default!, default!, default!, default).ReturnsForAnyArgs(
            new RecoveryEnd(RecoveryEnding.Recovered, new Done("recovery-1", ProcessFinished: false, "Main-ReparoEvent_1", new[] { 3 }, new Dictionary<string, JsonElement>
            {
                ["last"] = JsonDocument.Parse("0").RootElement,
            })));

        RunProcess();

        Assert.Equal(new[] { "close the card", "open 4", "approve 4", "close the card", "close" }, performed.SkipWhile(done => done != "approve 3").Skip(1));
        Assert.Contains("[Reparo.run] Reparo's Continuation takes pass 3 of 'Requests left?', which its condition doesn't pick (case_id=1)", logged);
        reparo.Received(1).ReportAsync("recovery-1", true);
    }

    [Theory]
    [InlineData("104", "approve")]
    [InlineData("106", "escalate")]
    [InlineData("105", "hold")]
    public void ASwitchRunsTheCaseItsExpressionPicksAndElseTheDefault(string request, string expected)
    {
        var route = new ReparoSwitch<string>
        {
            Expression = new InArgument<string>(request),
            Cases = { ["104"] = EventDoing("ReparoEvent_4", null, _ => "approve"), ["106"] = EventDoing("ReparoEvent_5", null, _ => "escalate") },
            Default = EventDoing("ReparoEvent_6", null, _ => "hold"),
        };
        process.Body.Clear();
        process.Body.Add(new ReparoActivity { Body = { route } });

        RunProcess();

        Assert.Equal(new[] { expected }, performed);
    }

    private ReparoEvent EventDoing(string idRef, Activity? before, Expression<Func<ActivityContext, string>> what)
    {
        var perform = new Perform(what, Did);
        var block = new ReparoEvent { Body = before is null ? perform : new Sequence { Activities = { before, perform } } };
        idRefs[block] = idRef;
        return block;
    }

    private void Did(string what)
    {
        performed.Add(what);
        if (what == failsOnce)
        {
            failsOnce = null;
            throw new NodeNotFoundException();
        }
    }

    private void RunProcess() => CompiledWorkflow.Run(process, idRefs: idRefs, reparo: reparo, logged: logged);

    private sealed class Card : NativeActivity
    {
        private readonly List<string> performed;

        public Card(List<string> performed) => this.performed = performed;

        public ActivityAction Body { get; set; } = new();

        protected override void Execute(NativeActivityContext context) => context.ScheduleAction(Body, Closed);

        protected override void Cancel(NativeActivityContext context)
        {
            performed.Add("cancel the card");
            base.Cancel(context);
        }

        private void Closed(NativeActivityContext context, ActivityInstance body) => performed.Add("close the card");
    }
}
