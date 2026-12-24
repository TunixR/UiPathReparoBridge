using System.Activities;
using System.Activities.Expressions;
using System.Activities.Statements;
using System.Data;
using Stopwatch = System.Diagnostics.Stopwatch;
using System.Globalization;
using System.Security;
using System.Text.Json;
using NSubstitute;
using Reparo.UiPathBridge.Core;
using UiPath.Core;
using UiPath.UIAutomationNext;
using UiPath.UIAutomationNext.Activities;
using UiPath.UIAutomationNext.Exceptions;
using Classic = UiPath.Core.Activities;

namespace Reparo.UiPathBridge.Activities.Tests;

public class UiLogTests
{
    private const string Window = "<wnd app='spendapp.exe' title='Spending requests' />";
    private const string Reason = "<wnd aaname='Decision' /><wnd ctrlname='Reason' />";

    private readonly IRecoveryClient reparo = Substitute.For<IRecoveryClient>();
    private readonly ReparoTask first = new() { DisplayName = "Write the reason" };
    private readonly ReparoTask failing = new()
    {
        DisplayName = "Confirm the approval",
        Body = new NTypeInto { Target = new() { FriendlyName = "'Approver'" }, Text = Computed("The Robot"), Fails = new NodeNotFoundException() },
    };

    private ReadElementState? states;

    // A loaded machine can take longer than the Bridge's half second to read a stand-in's state.
    private TimeSpan stateReadLimit = TimeSpan.FromSeconds(30);

    private JsonElement payload;
    private readonly List<string> log = new();
    private Func<ReparoActivity, Activity> handled = activity => activity;
    private int passes;

    public UiLogTests() =>
        reparo.RecoverAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(call =>
        {
            payload = JsonDocument.Parse(call.ArgAt<string>(0)).RootElement;
            return new RecoveryEnd(RecoveryEnding.Failed, new Done("recovery-1", ProcessFinished: false, TaskId: null, Array.Empty<int>(), new Dictionary<string, JsonElement>()));
        });

    [Fact]
    public void TheUiLogSaysWhatAUiPathActivityDidAndTheErroredActivityWhatFailed()
    {
        var started = DateTime.UtcNow.AddMilliseconds(-1);

        var logged = TheEvent(new Sequence
        {
            Activities = { new NTypeInto { Target = new() { FriendlyName = "'Reason'", ScopeSelectorArgument = Window, FullSelectorArgument = Reason }, Text = Computed("Over budget") } },
        });

        var at = DateTime.ParseExact(logged["timestamp"]!, "yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
        Assert.InRange(at, started, DateTime.UtcNow);
        Assert.Equal(
            ("Main-ReparoTask_1", "type_into", "Spending requests", "Over budget", "'Reason'", "Decision"),
            (logged["task_id"], logged["action_type"], logged["application"], logged["input"], logged["ui_element_target"], logged["ui_group"]));
        var errored = payload.GetProperty("errored_act");
        Assert.Equal(
            ("2", "type_into", "The Robot", "Spending requests"),
            (errored.GetProperty("event_id").GetString(), errored.GetProperty("action_type").GetString(), errored.GetProperty("input").GetString(), errored.GetProperty("application").GetString()));
    }

    [Fact]
    public void AClassicUiPathActivityIsKnownByItsSelector()
    {
        var click = new Classic.Click
        {
            Target = new() { Selector = "<wnd app='spendapp.exe' /><wnd aaname='Decision' /><ctrl name='Approve' role='push button' />" },
            ClickType = UiPath.Core.ClickType.CLICK_DOUBLE,
        };

        var logged = TheEvent(click);

        Assert.Equal(("click", "CLICK_DOUBLE", "Approve", "Decision"), (logged["action_type"], logged["input"], logged["ui_element_target"], logged["ui_group"]));
    }

    [Fact]
    public void ASelectorTheAuthorComputesIsSentAsTheExpressionTheyWrote()
    {
        var selector = new WrittenExpression { ExpressionText = "\"<ctrl name='\" + requester + \"' />\"" };

        var logged = TheEvent(new Classic.Click { Target = new() { Selector = new InArgument<string>(selector) } });

        Assert.Equal(("\"<ctrl name='\" + requester + \"' />\"", "root"), (logged["ui_element_target"], logged["ui_group"]));
    }

    [Fact]
    public void AReadIsLoggedWithWhatItReadAndACheckNever()
    {
        var budget = new Variable<string>();

        var logged = TheEvent(new Sequence
        {
            Variables = { budget },
            Activities =
            {
                new NGetText { Target = new() { ScopeSelectorArgument = Window, FullSelectorArgument = "<wnd ctrlname='RemainingBudget' />" }, TextString = budget, Reads = "12 EUR" },
                new NCheckState { Target = new() { FriendlyName = "'Approve'" } },
            },
        });

        Assert.Equal(
            ("get_text", Window + "<wnd ctrlname='RemainingBudget' />", "root", "12 EUR", "12 EUR"),
            (logged["action_type"], logged["ui_element_target"], logged["ui_group"], logged["previous_state"], logged["current_state"]));
    }

    [Fact]
    public void AUiPathActivityThatFillsAnInOutArgumentIsARead()
    {
        var requests = new Variable<DataTable>();

        var logged = TheEvent(new Sequence
        {
            Variables = { requests },
            Activities = { new Classic.ExtractData { Target = new() { Selector = "<webctrl tag='TABLE' />" }, DataTable = requests } },
        });

        Assert.Equal(("extract_data", "Request,Amount\n104,12.5\n105,7"), (logged["action_type"], logged["current_state"]));
    }

    [Fact]
    public void WhatAUiPathActivityIsBuiltFromIsNotLogged()
    {
        var logged = TheEvent(new Classic.SetValue { Target = new() { Selector = "<wnd aaname='Decision' /><wnd aaname='Reason' />" }, Text = "Over budget" });

        Assert.Equal(("set_value", "Over budget", "Reason"), (logged["action_type"], logged["input"], logged["ui_element_target"]));
    }

    [Fact]
    public void AFailureTheAuthorHandledNeverShowsAndItsFallbackIsTheEventsOneAction()
    {
        var fallback = new TryCatch
        {
            Try = new NClick { Target = new() { FriendlyName = "'Approve'" }, Fails = new InvalidOperationException() },
            Catches = { new Catch<InvalidOperationException> { Action = new() { Handler = new NClick { Target = new() { Text = "Approve anyway" }, ClickType = NClickType.Double } } } },
        };

        var logged = TheEvent(fallback);

        Assert.Equal(("click", "Double", "Approve anyway"), (logged["action_type"], logged["input"], logged["ui_element_target"]));
        reparo.ReceivedWithAnyArgs(1).RecoverAsync(default!, default!, default!, default, default);
    }

    public static TheoryData<string> ActivitiesThatMayHaveFailed => new() { "Modern action that failed", "Modern read that failed", "Classic action" };

    [Theory]
    [MemberData(nameof(ActivitiesThatMayHaveFailed))]
    public void AUiPathActivityThatContinuesOnErrorIsNeverLoggedWhenItMayHaveFailed(string kind)
    {
        Activity activity = kind switch
        {
            "Modern action that failed" => new NClick { Target = new() { FriendlyName = "'Approve'" }, ContinueOnError = true, Fails = new NodeNotFoundException() },
            "Modern read that failed" => new NGetText { Target = new() { FriendlyName = "'Remaining budget'" }, ContinueOnError = true, Fails = new NodeNotFoundException() },
            _ => new Classic.Click { Target = new() { Selector = Window + "<wnd ctrlname='Approve' />" }, ContinueOnError = true },
        };

        var logged = TheEvent(activity);

        Assert.Equal("none", logged["action_type"]);
    }

    [Fact]
    public void AModernUiPathActivityThatContinuesOnErrorAndOutputsItsElementSucceeded()
    {
        UiElement.Show(Window + "<wnd ctrlname='Urgent' />", ("aastate", "focusable"), ("text", "checked"));

        var logged = TheEvent(new NClick { Target = new() { ScopeSelectorArgument = Window, FullSelectorArgument = "<wnd ctrlname='Urgent' />" }, ContinueOnError = true });

        Assert.Equal("click", logged["action_type"]);
    }

    [Fact]
    public void AModernActionThatContinuedOnErrorAndFailedLeavesTheNextAsTheEventsOneAction()
    {
        var logged = TheEvent(new Sequence
        {
            Activities =
            {
                new NClick { Target = new() { FriendlyName = "'Approve'" }, ContinueOnError = true, Fails = new NodeNotFoundException() },
                new NTypeInto { Target = new() { FriendlyName = "'Reason'" }, Text = "Over budget" },
            },
        });

        Assert.Equal("type_into", logged["action_type"]);
    }

    [Fact]
    public void AnActionThatRunsAgainIsStillTheEventsOneAction()
    {
        var logged = TheEvent(Classic.RetryScope.Of(new NClick { Target = new() { FriendlyName = "'Approve'" } }, until: new LambdaValue<bool>(_ => SecondPassEnded())));

        Assert.Equal("click", logged["action_type"]);
    }

    [Fact]
    public void AClassicActionThatContinuesOnErrorAndRunsAgainIsStillTheEventsOneAction()
    {
        var click = new Classic.Click { Target = new() { Selector = Window + "<wnd ctrlname='Approve' />" }, ContinueOnError = true };

        var logged = TheEvent(Classic.RetryScope.Of(click, until: new LambdaValue<bool>(_ => SecondPassEnded())));

        Assert.Equal("none", logged["action_type"]);
    }

    [Fact]
    public void SecureTextIsNeverRead()
    {
        var password = new SecureString();
        password.AppendChar('x');

        var logged = TheEvent(new NTypeInto { Target = new() { FriendlyName = "'Password'" }, SecureText = new LambdaValue<SecureString>(_ => password) });

        Assert.Equal(("type_into", "***"), (logged["action_type"], logged["input"]));
    }

    [Fact]
    public void AnActionIsLoggedWithWhatItsElementShowsBeforeAndAfterIt()
    {
        var urgent = UiElement.Show(Window + "<wnd ctrlname='Urgent' />", ("aastate", "focusable"), ("text", "unchecked"));

        var logged = TheEvent(new NClick
        {
            Target = new() { ScopeSelectorArgument = Window, FullSelectorArgument = "<wnd ctrlname='Urgent' />" },
            Does = () => urgent.Shows("text", "checked"),
        });

        Assert.Equal(("unchecked", "checked"), (logged["previous_state"], logged["current_state"]));
    }

    [Fact]
    public void AClassicActionIsLoggedWithWhatTheElementItsSelectorFindsShows()
    {
        UiElement.Show(Window + "<wnd ctrlname='Send' />", ("aastate", "focusable"), ("text", "Send"));

        var logged = TheEvent(new Classic.Click { Target = new() { Selector = Window + "<wnd ctrlname='Send' />" } });

        Assert.Equal(("Send", "Send"), (logged["previous_state"], logged["current_state"]));
    }

    public static TheoryData<string, (string, object)[]> ElementsThatCannotBeRead => new()
    {
        { "<wnd ctrlname='Missing' />", Array.Empty<(string, object)>() },
        { "<wnd ctrlname='Blank' />", new (string, object)[] { ("aastate", "focusable") } },
        { "<wnd ctrlname='Hidden' />", new (string, object)[] { ("text", "4321") } },
    };

    [Theory]
    [MemberData(nameof(ElementsThatCannotBeRead))]
    public void AnElementThatCannotBeReadGivesAPlaceholder(string field, (string, object)[] attributes)
    {
        if (attributes.Length > 0)
        {
            UiElement.Show(Window + field, attributes);
        }

        var logged = TheEvent(new NClick { Target = new() { ScopeSelectorArgument = Window, FullSelectorArgument = field } });

        Assert.Equal(("[Previous state unavailable]", "[Current state unavailable]"), (logged["previous_state"], logged["current_state"]));
    }

    [Fact]
    public void AnElementTheAuthorFindsWithAnExpressionHasAStateOnlyOnceTheActionFoundIt()
    {
        UiElement.Show(Window, ("aastate", "focusable"), ("text", "Spending requests"));
        UiElement.Show(Window + "<wnd ctrlname='Approve' />", ("aastate", "focusable"), ("text", "Approve"));

        var logged = TheEvent(new NClick { Target = new() { ScopeSelectorArgument = Window, FullSelectorArgument = Computed("<wnd ctrlname='Approve' />") } });

        Assert.Equal(("[Previous state unavailable]", "Approve"), (logged["previous_state"], logged["current_state"]));
    }

    public static TheoryData<string, (string, object)> PasswordFields => new()
    {
        { "<wnd ctrlname='Pin' />", ("aastate", "focusable, protected") },
        { "<webctrl id='password' tag='INPUT' />", ("type", "password") },
    };

    [Theory]
    [MemberData(nameof(PasswordFields))]
    public void APasswordFieldsTextIsNeverRead(string field, (string, object) says)
    {
        var password = UiElement.Show(Window + field, ("aastate", "enabled"), ("text", ""), says);

        var logged = TheEvent(new NTypeInto { Target = new() { ScopeSelectorArgument = Window, FullSelectorArgument = field }, Text = "4321", Does = () => password.Shows("text", "4321") });

        Assert.Equal(("***", "***"), (logged["previous_state"], logged["current_state"]));
    }

    public static TheoryData<string> StatesNobodyCanRead => new() { "throws", "never answers" };

    [Theory]
    [MemberData(nameof(StatesNobodyCanRead))]
    public void AStateThatCannotBeReadGivesAPlaceholderAndHoldsTheActionHalfASecondAtMost(string read)
    {
        using var testEnded = new ManualResetEventSlim();
        stateReadLimit = UiTracker.DefaultStateReadLimit;
        states = _ => read == "throws" ? throw new InvalidOperationException() : testEnded.Wait(TimeSpan.FromSeconds(30)).ToString();
        var clock = Stopwatch.StartNew();

        var logged = TheEvent(new NClick { Target = new() { FriendlyName = "'Approve'" } });

        testEnded.Set();
        Assert.Equal(("[Previous state unavailable]", "[Current state unavailable]"), (logged["previous_state"], logged["current_state"]));
        Assert.InRange(clock.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void AStateIsReadOnNoThreadOfThePoolBecauseAReadThatNeverAnswersWouldKeepIt()
    {
        states = _ => $"from the pool: {Thread.CurrentThread.IsThreadPoolThread}";

        var logged = TheEvent(new NClick { Target = new() { FriendlyName = "'Approve'" } });

        Assert.Equal(("from the pool: False", "from the pool: False"), (logged["previous_state"], logged["current_state"]));
    }

    [Fact]
    public void TwoUiActionsThatSucceedInOneTaskAreAProcessBugThatReparoNeverGets()
    {
        first.Body = new Sequence
        {
            Activities = { new NClick { Target = new() { FriendlyName = "'Approve'" } }, new NTypeInto { Target = new() { FriendlyName = "'Reason'" }, Text = "Over budget" } },
        };

        Assert.Throws<ProcessBugException>(Run);

        reparo.DidNotReceiveWithAnyArgs().RecoverAsync(default!, default!, default!, default, default);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AClassicActionThatContinuesOnErrorCountsAsTheEventsOneAction(bool classicIsLast)
    {
        var classic = new Classic.Click { Target = new() { Selector = Window + "<wnd ctrlname='Approve' />" }, ContinueOnError = true };
        var other = new NTypeInto { Target = new() { FriendlyName = "'Reason'" }, Text = "Over budget" };
        first.Body = new Sequence { Activities = { classicIsLast ? other : classic, classicIsLast ? classic : other } };

        Assert.Throws<ProcessBugException>(Run);

        reparo.DidNotReceiveWithAnyArgs().RecoverAsync(default!, default!, default!, default, default);
    }

    [Fact]
    public void OutsideATaskNoUiPathActivityWaitsForItsElementsStateToBeRead()
    {
        var read = new List<string>();
        states = activity =>
        {
            read.Add(activity.TypeName);
            return null;
        };
        var refresh = new NClick { Target = new() { FriendlyName = "'Refresh'" } };
        handled = activity => new TryCatch
        {
            Try = activity,
            Catches = { new Catch<NodeNotFoundException> { Action = new() { Handler = new Sequence { Activities = { refresh, new Rethrow() } } } } },
        };

        TheEvent(new NCheckState { Target = new() { FriendlyName = "'Approve'" } });

        Assert.Equal(new[] { "NTypeInto" }, read.Distinct());
    }

    [Fact]
    public void AUiPathActivityThatCannotBeReadIsLeftOutAndTheRunGoesOn()
    {
        var logged = TheEvent(Classic.RetryScope.Of(new Unreadable(), until: new LambdaValue<bool>(_ => SecondPassEnded())));

        Assert.Equal("none", logged["action_type"]);
        Assert.Equal(
            $"[Reparo.run] The UI log misses a UiPath activity that couldn't be read: TargetInvocationException (case_id={CompiledWorkflow.JobKey})",
            Assert.Single(log, line => line.Contains("UI log", StringComparison.Ordinal)));
    }

    private bool SecondPassEnded() => ++passes == 2;

    private static InArgument<string> Computed(string text) => new LambdaValue<string>(_ => text);

    private Dictionary<string, string?> TheEvent(Activity body)
    {
        first.Body = body;
        Assert.Throws<NodeNotFoundException>(Run);
        return Assert.Single(payload.GetProperty("ui_log").EnumerateArray()).Deserialize<Dictionary<string, string?>>()!;
    }

    private void Run()
    {
        var activity = new ReparoActivity { DisplayName = "Approve the request", Body = { first, failing } };
        var idRefs = new Dictionary<object, string> { [activity] = "ReparoActivity_1", [first] = "ReparoTask_1", [failing] = "ReparoTask_2" };
        var process = new ReparoProcess { Body = { handled(activity) } };
        CompiledWorkflow.Run(process, idRefs: idRefs, reparo: reparo, logged: log, foreground: "Spending requests", states: states, stateReadLimit: stateReadLimit);
    }

    private sealed class Unreadable : CodeActivity
    {
        public static object Target => throw new InvalidOperationException();

        protected override void Execute(CodeActivityContext context)
        {
        }
    }

    private sealed class WrittenExpression : CodeActivity<string>, ITextExpression
    {
        public string ExpressionText { get; init; } = "";

        public string Language => "VB";

        public System.Linq.Expressions.Expression GetExpressionTree() => throw new NotSupportedException();

        protected override string Execute(CodeActivityContext context) => "<ctrl name='Ana' />";
    }
}
