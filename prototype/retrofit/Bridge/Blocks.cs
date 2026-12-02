// PROTOTYPE for ReparoHome#83, extended for #84 (Reparo While, Reparo Switch): throwaway, never merged.
// The six Reparo blocks with the properties the map decided, and only enough runtime to run them as plain
// containers: no Recovery, no Continuation (earlier prototypes cover those). The question here is authoring.
using System;
using System.Activities;
using System.Activities.Statements;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using UiPath.Robot.Activities.Api;

namespace Reparo.UiPathBridge
{
    static class Log
    {
        public static void Info(ActivityContext c, string s)
        {
            try { c.GetExtension<IExecutorRuntime>()?.LogMessage(new LogMessage { EventType = System.Diagnostics.TraceEventType.Information, Message = "[Reparo.run] " + s }); } catch { }
        }
    }

    /// <summary>Runs a list of children in order.</summary>
    public abstract class ReparoSequenceBlock : NativeActivity
    {
        protected abstract Collection<Activity> Children(NativeActivityContext context);
        readonly Variable<int> next = new Variable<int>("next");

        protected override void CacheMetadata(NativeActivityMetadata metadata)
        {
            base.CacheMetadata(metadata);
            metadata.AddImplementationVariable(next);
        }

        protected override void Execute(NativeActivityContext context) { Start(context); ScheduleNext(context, null); }
        protected virtual void Start(NativeActivityContext context) { }

        void ScheduleNext(NativeActivityContext context, ActivityInstance _)
        {
            var i = next.Get(context);
            var children = Children(context);
            if (i >= children.Count) return;
            next.Set(context, i + 1);
            context.ScheduleActivity(children[i], ScheduleNext);
        }
    }

    [DisplayName("Reparo Process")]
    [Description("Holds a Process and its Variables. Every UiPath activity of the Process goes in a Reparo Event inside it.")]
    [System.Windows.Markup.ContentProperty("Nodes")]
    public sealed class ReparoProcess : ReparoSequenceBlock
    {
        public ReparoProcess() => Constraints.Add(Rules.Make<ReparoProcess>(Rules.Process));

        [Browsable(false)] public Collection<Activity> Nodes { get; } = new();
        [Browsable(false)] public Collection<Variable> Variables { get; } = new();

        [Category("Input")]
        [DisplayName("Case id")]
        [Description("Optional. Groups the runs of one business case. Unset: the outer run's case id, else the job Key, else \"1\".")]
        public InArgument<string> CaseId { get; set; }

        protected override Collection<Activity> Children(NativeActivityContext c) => Nodes;

        protected override void CacheMetadata(NativeActivityMetadata metadata)
        {
            base.CacheMetadata(metadata);
            metadata.SetVariablesCollection(Variables);
        }

        protected override void Start(NativeActivityContext context) => Log.Info(context, $"Process {DisplayName} starts, case id '{CaseId?.Get(context)}'");
    }

    [DisplayName("Reparo Activity")]
    [Description("Groups the Events of one Activity.")]
    [System.Windows.Markup.ContentProperty("Events")]
    public sealed class ReparoActivity : ReparoSequenceBlock
    {
        public ReparoActivity() => Constraints.Add(Rules.Make<ReparoActivity>(Rules.Activity));

        [Browsable(false)] public Collection<Activity> Events { get; } = new();

        [Category("Reparo")]
        [Description("Whether Reparo may recover a UI failure here. An expression, evaluated when the Activity starts, such as in_TransactionItem.RetryNo = 0.")]
        public InArgument<bool> Recoverable { get; set; } = new InArgument<bool>(true);

        [Category("Reparo")]
        [DisplayName("Recovery task")]
        [Description("Experimental, eval only: the task sent to the agent. Blank: the Activity's display name.")]
        public InArgument<string> RecoveryTask { get; set; }

        protected override Collection<Activity> Children(NativeActivityContext c) => Events;

        protected override void Start(NativeActivityContext context) => Log.Info(context, $"Activity {DisplayName}: Recoverable={Recoverable?.Get(context)}");
    }

    /// <summary>What Reparo Event and Reparo Subprocess share: one body, Secret, Recoverable.</summary>
    [System.Windows.Markup.ContentProperty("Body")]
    public abstract class ReparoEventBase : NativeActivity
    {
        [Browsable(false)] public Activity Body { get; set; }

        [Category("Reparo")]
        [Description("Masks the Event's input and states in the UI log. An Event that types secure text is secret already.")]
        public bool Secret { get; set; }

        [Category("Reparo")]
        [Description("Whether Reparo may recover a UI failure in this Event. An expression, evaluated when the Event starts.")]
        public InArgument<bool> Recoverable { get; set; } = new InArgument<bool>(true);

        protected override void Execute(NativeActivityContext context)
        {
            Log.Info(context, $"{GetType().Name} {DisplayName}: Recoverable={Recoverable?.Get(context)} Secret={Secret}");
            if (Body != null) context.ScheduleActivity(Body);
        }
    }

    [DisplayName("Reparo Event")]
    [Description("One Event: UiPath activities with no body of their own, which a Sequence may group and a Try Catch or Retry Scope may wrap.")]
    public sealed class ReparoEvent : ReparoEventBase
    {
        public ReparoEvent() => Constraints.Add(Rules.Make<ReparoEvent>((a, p) => Rules.Event(a, p)));
    }

    [DisplayName("Reparo Subprocess")]
    [Description("The Event whose body is one Invoke Workflow File.")]
    public sealed class ReparoSubprocess : ReparoEventBase
    {
        public ReparoSubprocess()
        {
            Constraints.Add(Rules.Make<ReparoSubprocess>((a, p) => Rules.Event(a, p)));
            Constraints.Add(Rules.Make<ReparoSubprocess>(Rules.Subprocess));
        }

        [Category("Reparo")]
        [Description("Whether the invoked file has its own Reparo Process. Studio fills it in from a literal path; declare it for an expression path.")]
        public bool Instrumented { get; set; }
    }

    [DisplayName("Reparo If")]
    [Description("An exclusive gateway between Events.")]
    public sealed class ReparoIf : ReparoSequenceBlock
    {
        public ReparoIf() => Constraints.Add(Rules.Make<ReparoIf>(Rules.If));

        [RequiredArgument]
        [Category("Input")]
        public InArgument<bool> Condition { get; set; }

        [Browsable(false)] public Collection<Activity> Then { get; } = new();
        [Browsable(false)] public Collection<Activity> Else { get; } = new();

        readonly Variable<bool> taken = new Variable<bool>("taken");

        protected override void CacheMetadata(NativeActivityMetadata metadata)
        {
            base.CacheMetadata(metadata);
            metadata.AddImplementationVariable(taken);
        }

        protected override void Start(NativeActivityContext context) => taken.Set(context, Condition.Get(context));
        protected override Collection<Activity> Children(NativeActivityContext c) => taken.Get(c) ? Then : Else;
    }

    [DisplayName("Reparo For Each")]
    [Description("A loop over a list that is one of the Variables, whose item is also one of the Variables.")]
    [System.Windows.Markup.ContentProperty("Nodes")]
    public sealed class ReparoForEach : ReparoSequenceBlock
    {
        public ReparoForEach() => Constraints.Add(Rules.Make<ReparoForEach>(Rules.ForEach));

        [Category("Input")]
        [Description("The name of the Variable holding the list.")]
        public string Over { get; set; }

        [Category("Input")]
        [Description("The name of the Variable that takes each item.")]
        public string Item { get; set; }

        [Browsable(false)] public Collection<Activity> Nodes { get; } = new();

        protected override Collection<Activity> Children(NativeActivityContext c) => Nodes; // PROTOTYPE: runs the body once
    }

    [DisplayName("Reparo While")]
    [Description("A loop that runs its body while a condition holds, checked before each pass (While) or after it (Do While). Its passes count like Reparo For Each's.")]
    [System.Windows.Markup.ContentProperty("Nodes")]
    public sealed class ReparoWhile : ReparoSequenceBlock
    {
        public ReparoWhile() => Constraints.Add(Rules.Make<ReparoWhile>(Rules.While));

        [RequiredArgument]
        [Category("Input")]
        [Description("Evaluated before each pass, or after it when Check first is off.")]
        public Activity<bool> Condition { get; set; }

        [Category("Input")]
        [DisplayName("Check first")]
        [Description("On: a While, checked before each pass. Off: a Do While, checked after it, so the body runs at least once.")]
        public bool CheckFirst { get; set; } = true;

        [Browsable(false)] public Collection<Activity> Nodes { get; } = new();

        protected override Collection<Activity> Children(NativeActivityContext c) => Nodes; // PROTOTYPE: runs the body once
    }

    /// <summary>What every Reparo Switch shares, whatever its expression's type.</summary>
    public abstract class ReparoSwitchBase : ReparoSequenceBlock
    {
        public abstract IEnumerable<Activity> AllNodes { get; }
        public abstract IEnumerable<(string Label, Collection<Activity> Nodes)> Arms { get; }
    }

    /// <summary>One case of a Reparo Switch: its value and the blocks it runs.</summary>
    [System.Windows.Markup.ContentProperty("Nodes")]
    public sealed class ReparoCase<T>
    {
        public T Value { get; set; }
        [Browsable(false)] public Collection<Activity> Nodes { get; } = new();
    }

    [DisplayName("Reparo Switch")]
    [Description("An exclusive gateway with one arm per value, and a Default.")]
    [System.Windows.Markup.ContentProperty("Cases")]
    public sealed class ReparoSwitch<T> : ReparoSwitchBase
    {
        public ReparoSwitch() => Constraints.Add(Rules.Make<ReparoSwitch<T>>(Rules.Switch<T>));

        [RequiredArgument]
        [Category("Input")]
        public InArgument<T> Expression { get; set; }

        [Browsable(false)] public Collection<ReparoCase<T>> Cases { get; } = new();
        [Browsable(false)] public Collection<Activity> Default { get; } = new();

        public override IEnumerable<Activity> AllNodes => Cases.SelectMany(c => c.Nodes).Concat(Default);
        public override IEnumerable<(string Label, Collection<Activity> Nodes)> Arms =>
            Cases.Select(c => ("Case " + c.Value, c.Nodes)).Append(("Default", Default));

        readonly Variable<int> arm = new Variable<int>("arm");

        protected override void CacheMetadata(NativeActivityMetadata metadata)
        {
            base.CacheMetadata(metadata);
            foreach (var n in Cases.SelectMany(c => c.Nodes)) metadata.AddChild(n);
            metadata.AddImplementationVariable(arm);
        }

        protected override void Start(NativeActivityContext context)
        {
            var v = Expression.Get(context);
            var i = Cases.ToList().FindIndex(c => Equals(c.Value, v));
            arm.Set(context, i);
        }

        protected override Collection<Activity> Children(NativeActivityContext c) => arm.Get(c) is var i && i >= 0 ? Cases[i].Nodes : Default;
    }
}
