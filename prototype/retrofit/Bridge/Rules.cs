// PROTOTYPE for ReparoHome#83, extended for #84: throwaway, never merged.
// Every Studio check on the Reparo blocks, as WF constraints: Studio's validation runs them while the author edits,
// shows each message on the block it names and in the Error List, and an error blocks Run.
using System;
using System.Activities;
using System.Activities.Expressions;
using System.Activities.Statements;
using System.Activities.Validation;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Reparo.UiPathBridge
{
    delegate IEnumerable<ValidationError> Rule<T>(T self, IReadOnlyList<Activity> parents);

    sealed class RunRule<T> : NativeActivity where T : Activity
    {
        public InArgument<T> Self { get; set; }
        public InArgument<IEnumerable<Activity>> Parents { get; set; }
        public Rule<T> Rule;

        protected override void Execute(NativeActivityContext context)
        {
            IEnumerable<ValidationError> errors;
            try { errors = Rule(Self.Get(context), (Parents.Get(context) ?? Enumerable.Empty<Activity>()).ToList()).ToList(); }
            catch (Exception e) { errors = new[] { new ValidationError("PROTOTYPE rule crashed: " + e.GetType().Name + " " + e.Message, true) }; }
            foreach (var e in errors) Constraint.AddValidationError(context, e);
        }
    }

    static class Rules
    {
        public static Constraint Make<T>(Rule<T> rule) where T : Activity
        {
            var self = new DelegateInArgument<T>("self");
            var vc = new DelegateInArgument<ValidationContext>("vc");
            var chain = new Variable<IEnumerable<Activity>>("chain");
            return new Constraint<T>
            {
                Body = new ActivityAction<T, ValidationContext>
                {
                    Argument1 = self,
                    Argument2 = vc,
                    Handler = new Sequence
                    {
                        Variables = { chain },
                        Activities =
                        {
                            new GetParentChain { ValidationContext = new InArgument<ValidationContext>(vc), Result = new OutArgument<IEnumerable<Activity>>(chain) },
                            new RunRule<T> { Self = new InArgument<T>(self), Parents = new InArgument<IEnumerable<Activity>>(chain), Rule = rule },
                        },
                    },
                },
            };
        }

        static ValidationError Error(string m, string property = null) => new ValidationError(m, false, property);
        static ValidationError Warning(string m, string property = null) => new ValidationError(m, true, property);
        static string N(Activity a) => $"'{a.DisplayName}'";

        // ---------- the tree as the author sees it: children through public properties ----------

        static readonly HashSet<string> SkipProps = new() { "Parent", "Implementation", "Constraints", "Variables", "Id", "DisplayName" };

        public static IEnumerable<Activity> Kids(object o)
        {
            if (o == null) yield break;
            if (o is ReparoSwitchBase sw) { foreach (var k in sw.AllNodes) yield return k; yield break; }
            foreach (var p in o.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (p.GetIndexParameters().Length > 0 || SkipProps.Contains(p.Name) || p.DeclaringType == typeof(Activity)) continue;
                if (typeof(Argument).IsAssignableFrom(p.PropertyType) || typeof(Variable).IsAssignableFrom(p.PropertyType)) continue;
                object v;
                try { v = p.GetValue(o); } catch { continue; }
                foreach (var k in Unwrap(v, 0)) yield return k;
            }
        }

        static IEnumerable<Activity> Unwrap(object v, int depth)
        {
            switch (v)
            {
                case null: yield break;
                case string: yield break;
                case Activity a when IsExpression(a): yield break;
                case Activity a: yield return a; yield break;
                case ActivityDelegate d: if (d.Handler != null) yield return d.Handler; yield break;
                case Variable: case Argument: yield break;
                case IEnumerable e:
                    foreach (var x in e) foreach (var k in Unwrap(x, depth)) yield return k;
                    yield break;
            }
            // Catch<T>, FlowStep, a Switch case: look one level into the holder.
            var t = v.GetType();
            if (depth < 2 && !t.IsPrimitive && !t.IsEnum && t.Namespace != null && (t.Namespace.StartsWith("System.Activities") || t.Namespace.StartsWith("UiPath")))
                foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (p.GetIndexParameters().Length > 0 || !(typeof(Activity).IsAssignableFrom(p.PropertyType) || typeof(ActivityDelegate).IsAssignableFrom(p.PropertyType) || typeof(IEnumerable).IsAssignableFrom(p.PropertyType)) || p.PropertyType == typeof(string)) continue;
                    object x;
                    try { x = p.GetValue(v); } catch { continue; }
                    foreach (var k in Unwrap(x, depth + 1)) yield return k;
                }
        }

        static bool IsExpression(Activity a) => a is ITextExpression || a.GetType().Namespace == "System.Activities.Expressions" || a.GetType().Name.StartsWith("Literal");

        public static IEnumerable<Activity> Subtree(Activity a) => Kids(a).SelectMany(k => new[] { k }.Concat(Subtree(k)));

        static bool IsBridge(Activity a) => a is ReparoProcess or ReparoActivity or ReparoEventBase or ReparoIf or ReparoForEach or ReparoWhile or ReparoSwitchBase;
        static string TypeName(Activity a) => a.GetType().Name;
        static bool IsInvoke(Activity a) => TypeName(a).StartsWith("InvokeWorkflowFile");
        static bool IsCard(Activity a) => Regex.IsMatch(TypeName(a), "ApplicationCard|^NBrowser|^OpenApplication|^AttachWindow|^OpenBrowser|^AttachBrowser|^ElementScope");
        // Containers an Event's body may use to group or wrap its UiPath activities.
        static bool IsBodyContainer(Activity a) => a is Sequence || a is TryCatch || TypeName(a) == "RetryScope";

        static object Prop(object o, string name)
        {
            var p = o.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            try { return p?.GetValue(o); } catch { return null; }
        }

        static string ExpressionText(Argument a) => a?.Expression switch
        {
            null => null,
            ITextExpression t => t.ExpressionText,
            var e => e.GetType().GetProperty("Value")?.GetValue(e) is { } lit ? "\"" + lit + "\"" : e.ToString(),
        };

        static IEnumerable<string> ExpressionTexts(Activity a) =>
            a.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => typeof(Argument).IsAssignableFrom(p.PropertyType) && p.GetIndexParameters().Length == 0)
                .Select(p => { try { return ExpressionText(p.GetValue(a) as Argument); } catch { return null; } })
                .Where(t => t != null);

        // ---------- what an Event's UiPath activities do (PROTOTYPE heuristic: by type name) ----------

        static bool IsUi(Activity a) => a.GetType().GetProperty("Target") != null || a.GetType().GetProperty("Selector") != null;
        static bool IsCheck(Activity a) => Regex.IsMatch(TypeName(a), "^N?(Check|Verify)|Exists$|^NWaitState|^WaitUiElement");
        static bool IsRead(Activity a) => Regex.IsMatch(TypeName(a), "^N?(Get|Extract|Find|Read)");
        static bool IsAction(Activity a) => IsUi(a) && !IsCheck(a) && !IsRead(a);

        public static bool TypesSecureText(Activity a)
        {
            if (TypeName(a) == "TypeSecureText") return true;
            if (Prop(a, "SecureText") is Argument s && s.Expression != null) return true;
            return Prop(a, "IsPassword") switch { bool b => b, Argument arg => ExpressionText(arg)?.Trim('"') is "True" or "true", _ => false };
        }

        // ---------- Variables ----------

        static readonly HashSet<Type> Scalars = new()
        {
            typeof(string), typeof(int), typeof(long), typeof(short), typeof(byte), typeof(double), typeof(float), typeof(decimal), typeof(bool), typeof(char),
            typeof(DateTime), typeof(DateTimeOffset), typeof(TimeSpan), typeof(Guid), typeof(Uri), typeof(Version), typeof(byte[]),
            typeof(System.Data.DataTable), typeof(System.Net.NetworkCredential),
        };

        /// <summary>Carried by its type: a scalar, or a list, set, queue or dictionary (String or Int32 keys) of carried types (ReparoHome#48).</summary>
        public static bool Carried(Type t)
        {
            if (Scalars.Contains(t) || t.IsEnum) return true;
            if (Nullable.GetUnderlyingType(t) is { } u) return Carried(u);
            if (t.IsArray) return Carried(t.GetElementType());
            if (t.IsGenericType)
            {
                var g = t.GetGenericTypeDefinition(); var a = t.GetGenericArguments();
                if (g == typeof(List<>) || g == typeof(HashSet<>) || g == typeof(Queue<>)) return Carried(a[0]);
                if (g == typeof(Dictionary<,>)) return (a[0] == typeof(string) || a[0] == typeof(int)) && Carried(a[1]);
            }
            return t.FullName is "Newtonsoft.Json.Linq.JObject" or "Newtonsoft.Json.Linq.JArray";
        }

        static bool HoldsSecureString(Type t) =>
            t == typeof(System.Security.SecureString) || (t.IsArray && HoldsSecureString(t.GetElementType())) || (t.IsGenericType && t.GetGenericArguments().Any(HoldsSecureString));

        static ReparoProcess ProcessOf(IReadOnlyList<Activity> parents) => parents.OfType<ReparoProcess>().FirstOrDefault();

        static Type ElementType(Type list) =>
            list.IsArray ? list.GetElementType()
            : list.GetInterfaces().Concat(new[] { list }).FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>))?.GetGenericArguments()[0];

        // ---------- the rules, block by block ----------

        public static IEnumerable<ValidationError> Process(ReparoProcess self, IReadOnlyList<Activity> parents)
        {
            if (parents.OfType<ReparoProcess>().Any())
                yield return Error("A Reparo Process can't hold another. Invoke the other workflow file through a Reparo Subprocess.");
            foreach (var e in BetweenActivities(self.Nodes)) yield return e;
            foreach (var v in self.Variables)
                if (!HoldsSecureString(v.Type) && !Carried(v.Type))
                    yield return Warning($"Variable '{v.Name}' ({v.Type.Name}) can't be carried to Reparo: a Recovery won't see or change it, and a Continuation gives it back its value from the failing Event's start.");
        }

        // Between Reparo Process and its Reparo Activities: Reparo If, Reparo For Each, and UiPath scopes that hold Reparo Activities.
        static IEnumerable<ValidationError> BetweenActivities(IEnumerable<Activity> nodes)
        {
            foreach (var n in nodes)
                switch (n)
                {
                    case ReparoActivity: break;
                    case ReparoIf i: foreach (var e in BetweenActivities(i.Then.Concat(i.Else))) yield return e; break;
                    case ReparoForEach f: foreach (var e in BetweenActivities(f.Nodes)) yield return e; break;
                    case ReparoWhile w: foreach (var e in BetweenActivities(w.Nodes)) yield return e; break;
                    case ReparoSwitchBase sw: foreach (var e in BetweenActivities(sw.AllNodes)) yield return e; break;
                    // ReparoHome#84: a Try Catch around Activities: its Catches and Finally run once Reparo has given up, so they stay plain UiPath.
                    case TryCatch tc when Subtree(tc).Any(k => k is ReparoActivity): if (tc.Try != null) foreach (var e in BetweenActivities(new[] { tc.Try })) yield return e; break;
                    case ReparoEventBase ev: yield return Error($"{N(ev)} sits outside a Reparo Activity. Put it in one."); break;
                    case ReparoProcess: break; // its own rule reports it
                    default:
                        if (Subtree(n).Any(k => k is ReparoActivity))
                            foreach (var e in BetweenActivities(Kids(n))) yield return e;
                        else
                            yield return Error($"{N(n)} is outside any Reparo Event. Every UiPath activity of a Process goes in a Reparo Event; between Events, only Reparo If, Reparo For Each and a Use Application/Browser card around Reparo Activities.");
                        break;
                }
        }

        public static IEnumerable<ValidationError> Activity(ReparoActivity self, IReadOnlyList<Activity> parents)
        {
            if (ProcessOf(parents) == null) yield return Error("A Reparo Activity goes inside a Reparo Process.");
            if (parents.OfType<ReparoActivity>().Any()) yield return Error("A Reparo Activity can't hold another.");
            if (self.Events.Count == 0) yield return Warning("This Reparo Activity holds no Reparo Event.");
            foreach (var e in InsideActivity(self.Events)) yield return e;
        }

        static IEnumerable<ValidationError> InsideActivity(IEnumerable<Activity> nodes)
        {
            foreach (var n in nodes)
                switch (n)
                {
                    case ReparoEventBase: break;
                    case ReparoIf i: foreach (var e in InsideActivity(i.Then.Concat(i.Else))) yield return e; break;
                    case ReparoForEach f: foreach (var e in InsideActivity(f.Nodes)) yield return e; break;
                    case ReparoWhile w: foreach (var e in InsideActivity(w.Nodes)) yield return e; break;
                    case ReparoSwitchBase sw: foreach (var e in InsideActivity(sw.AllNodes)) yield return e; break;
                    case ReparoActivity or ReparoProcess: break; // their own rules report it
                    default:
                        yield return IsCard(n) || Kids(n).Any()
                            ? Error($"{N(n)} can't sit inside a Reparo Activity. Put a Use Application/Browser card around the Reparo Activity, and every other UiPath activity in a Reparo Event.")
                            : Error($"{N(n)} is outside any Reparo Event. Put it in one.");
                        break;
                }
        }

        public static IEnumerable<ValidationError> Event(ReparoEventBase self, IReadOnlyList<Activity> parents)
        {
            if (!parents.OfType<ReparoActivity>().Any()) yield return Error("A Reparo Event goes inside a Reparo Activity.");
            var flat = new List<Activity>();
            foreach (var e in Body(self, self.Body, flat)) yield return e;

            var actions = flat.Where(IsAction).ToList();
            if (actions.Count > 1)
                yield return Warning($"This Event holds {actions.Count} actions ({string.Join(", ", actions.Select(N))}). It logs only the one that succeeds: if both can succeed, split them into two Events. A Try Catch fallback is fine.");

            var process = ProcessOf(parents);
            if (process != null && (self.Secret || flat.Any(TypesSecureText)))
            {
                var texts = flat.SelectMany(ExpressionTexts).ToList();
                foreach (var v in process.Variables.Where(v => !HoldsSecureString(v.Type) && Carried(v.Type)))
                    if (texts.Any(t => Regex.IsMatch(t, $@"(?<![\w.]){Regex.Escape(v.Name)}(?!\w)", RegexOptions.IgnoreCase)))
                        yield return Warning($"This Secret Event uses Variable '{v.Name}', which is sent to Reparo in clear. The UI log shows ***, but the Variables carry its value. Hold the secret in a SecureString Variable.", nameof(self.Secret));
            }
        }

        static IEnumerable<ValidationError> Body(ReparoEventBase ev, Activity a, List<Activity> flat)
        {
            if (a == null) yield break;
            if (IsBridge(a)) { yield return Error($"{N(a)} can't sit in an Event's body."); yield break; }
            if (IsInvoke(a) && ev is ReparoEvent) { yield return Error($"{N(a)} invokes a workflow file: put it in a Reparo Subprocess instead of a Reparo Event."); yield break; }
            if (IsCard(a)) { yield return Error($"{N(a)} can't sit in an Event's body: it closes an app it opened before Reparo sees the failure. Put it around the Reparo Activity."); yield break; }
            if (IsBodyContainer(a)) { foreach (var k in Kids(a)) foreach (var e in Body(ev, k, flat)) yield return e; yield break; }
            if (Kids(a).Any()) { yield return Error($"{N(a)} holds activities of its own. An Event's body holds only UiPath activities with no body, which a Sequence may group and a Try Catch or Retry Scope may wrap. Split it into Events, with a Reparo If or Reparo For Each between them."); yield break; }
            flat.Add(a);
        }

        public static string ProjectDir;

        public static IEnumerable<ValidationError> Subprocess(ReparoSubprocess self, IReadOnlyList<Activity> parents)
        {
            var invokes = self.Body == null ? new List<Activity>() : new[] { self.Body }.Concat(Subtree(self.Body)).Where(IsInvoke).ToList();
            var others = self.Body == null ? new List<Activity>() : new[] { self.Body }.Concat(Subtree(self.Body)).Where(a => !IsInvoke(a) && !IsBodyContainer(a)).ToList();
            if (invokes.Count != 1 || others.Count > 0)
            {
                yield return Error("A Reparo Subprocess holds exactly one Invoke Workflow File, and nothing else.");
                yield break;
            }
            var invoke = invokes[0];
            var path = ExpressionText(Prop(invoke, "WorkflowFileName") as Argument);
            var literal = path != null && Regex.IsMatch(path, "^\"[^\"]+\"$") ? path.Trim('"') : null;
            if (literal != null)
            {
                var hasProcess = FileHasReparoProcess(literal);
                if (hasProcess != null && hasProcess != self.Instrumented)
                    yield return Error(hasProcess.Value
                        ? $"'{literal}' has its own Reparo Process, so this Subprocess is instrumented: tick Instrumented."
                        : $"'{literal}' has no Reparo Process, so this Subprocess isn't instrumented: untick Instrumented.", nameof(self.Instrumented));
            }
            else if (path != null)
                yield return Warning($"The invoked path is an expression ({path}), so Studio can't check Instrumented. Make sure it says whether that file has its own Reparo Process.", nameof(self.Instrumented));
            if (!self.Instrumented && Prop(invoke, "UnSafe") is true)
                yield return Warning("An uninstrumented Isolated invoke: the Bridge may not get the original exception type back from the child process, so it may not tell a UI failure from another one.");
        }

        /// <summary>Whether a workflow file of the project holds a Reparo Process; null when it can't be read.</summary>
        public static bool? FileHasReparoProcess(string relative)
        {
            foreach (var dir in new[] { ProjectDir, Environment.CurrentDirectory }.Where(d => d != null))
            {
                var f = Path.Combine(dir, relative);
                if (File.Exists(f)) return Regex.IsMatch(File.ReadAllText(f), @"<\w+:ReparoProcess[\s>]");
            }
            return null;
        }

        public static IEnumerable<ValidationError> If(ReparoIf self, IReadOnlyList<Activity> parents)
        {
            if (ProcessOf(parents) == null) yield return Error("A Reparo If goes inside a Reparo Process.");
            if (self.Then.Count == 0 && self.Else.Count == 0) yield return Warning("Both arms of this Reparo If are empty.");
        }

        public static IEnumerable<ValidationError> While(ReparoWhile self, IReadOnlyList<Activity> parents)
        {
            if (ProcessOf(parents) == null) yield return Error("A Reparo While goes inside a Reparo Process.");
            if (self.Nodes.Count == 0) yield return Warning("This Reparo While has an empty body.");
        }

        public static IEnumerable<ValidationError> Switch<T>(ReparoSwitch<T> self, IReadOnlyList<Activity> parents)
        {
            if (ProcessOf(parents) == null) yield return Error("A Reparo Switch goes inside a Reparo Process.");
            foreach (var dup in self.Cases.GroupBy(c => c.Value).Where(g => g.Count() > 1)) yield return Error($"Two cases of this Reparo Switch have the value {dup.Key}.");
        }

        public static IEnumerable<ValidationError> ForEach(ReparoForEach self, IReadOnlyList<Activity> parents)
        {
            var process = ProcessOf(parents);
            if (process == null) { yield return Error("A Reparo For Each goes inside a Reparo Process."); yield break; }
            var over = process.Variables.FirstOrDefault(v => v.Name == self.Over);
            var item = process.Variables.FirstOrDefault(v => v.Name == self.Item);
            if (string.IsNullOrEmpty(self.Over)) yield return Error("Pick the Variable that holds the list.", nameof(self.Over));
            else if (over == null) yield return Error($"'{self.Over}' isn't one of the Reparo Process's Variables.", nameof(self.Over));
            else if (over.Type == typeof(string) || ElementType(over.Type) == null) yield return Error($"Variable '{over.Name}' ({over.Type.Name}) isn't a list.", nameof(self.Over));
            if (string.IsNullOrEmpty(self.Item)) yield return Error("Pick the Variable that takes each item.", nameof(self.Item));
            else if (item == null) yield return Error($"'{self.Item}' isn't one of the Reparo Process's Variables.", nameof(self.Item));
            else if (over != null && ElementType(over.Type) is { } et && !item.Type.IsAssignableFrom(et))
                yield return Error($"Variable '{item.Name}' is {item.Type.Name}, but the items of '{over.Name}' are {et.Name}.", nameof(self.Item));
            if (self.Nodes.Count == 0) yield return Warning("This Reparo For Each has an empty body.");
        }
    }
}
