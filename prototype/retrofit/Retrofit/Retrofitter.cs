// PROTOTYPE for ReparoHome#84: throwaway, never merged.
// The retrofit transform: an existing XAML workflow in, the same workflow wrapped in the Bridge's blocks out, plus a
// report of what it wrapped, moved, refused and left for the author. Pure XML: no UiPath or Workflow reference, so the
// Studio command and the command-line tool run the same code.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Reparo.UiPathBridge.Retrofit
{
    public sealed class Report
    {
        public readonly List<(string Kind, string Text)> Lines = new();
        public bool Refused;
        public void Add(string kind, string text) => Lines.Add((kind, text));
        public override string ToString() => string.Join("\n", Lines.Select(l => $"{l.Kind,-8} {l.Text}"));
    }

    public static class Retrofitter
    {
        static readonly XNamespace A = "http://schemas.microsoft.com/netfx/2009/xaml/activities";
        static readonly XNamespace UI = "http://schemas.uipath.com/workflow/activities";
        static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
        static readonly XNamespace SAP2010 = "http://schemas.microsoft.com/netfx/2010/xaml/activities/presentation";
        static readonly XNamespace SCG = "clr-namespace:System.Collections.Generic;assembly=System.Private.CoreLib";
        public static readonly XNamespace R = "clr-namespace:Reparo.UiPathBridge;assembly=Reparo.UiPathBridge.Activities";
        static readonly XName IdRefAttr = SAP2010 + "WorkflowViewState.IdRef";
        static readonly XName AnnotationAttr = SAP2010 + "Annotation.AnnotationText";

        enum Kind { Seq, If, While, ForEach, Switch, Wrapper, Invoke, Scope, Refused, LoopJump, Leaf }

        sealed class Var { public string Name, Type, From; }

        sealed class Run
        {
            public Report Report = new();
            public Func<string, bool?> HasProcess;
            public readonly List<Var> Vars = new();
            public readonly Dictionary<string, int> Ids = new();
            public readonly List<XElement> ProcessVars = new();
            public int Generated;
        }

        /// <summary>Retrofits one workflow file. hasProcess tells whether an invoked file (relative path) holds a Reparo Process; null when unknown.</summary>
        public static Report Apply(XDocument doc, string file, Func<string, bool?> hasProcess)
        {
            var run = new Run { HasProcess = hasProcess };
            var rep = run.Report;
            var root = doc.Root;
            var body = root.Elements().FirstOrDefault(e => !e.Name.LocalName.Contains('.') && e.Name.Namespace != X);
            if (body == null) { rep.Refused = true; rep.Add("REFUSE", $"{file}: no root activity."); return rep; }
            if (root.Descendants().Any(e => e.Name.Namespace == R))
            { rep.Refused = true; rep.Add("REFUSE", $"{file}: already holds Reparo blocks. Retrofit a file once; finish it by hand."); return rep; }
            if (body.Name.LocalName is "Flowchart" or "StateMachine")
            { rep.Refused = true; rep.Add("REFUSE", $"{file}: its root is a {body.Name.LocalName}. The blocks hold a sequence, loops and conditions; a {body.Name.LocalName} has none of them. File left unchanged."); return rep; }
            if (ClassOf(body) == Kind.Seq && !Children(body).Any())
            { rep.Refused = true; rep.Add("REFUSE", $"{file}: the root Sequence is empty. Drop a Reparo Process instead: it comes with a starter Activity and Event."); return rep; }
            if (UiCount(body) == 0)
            { rep.Refused = true; rep.Add("REFUSE", $"{file}: no UI activity, so nothing for Reparo to recover. File left unchanged; invoke it from an Event as it is."); return rep; }

            foreach (var a in root.DescendantsAndSelf().Attributes(IdRefAttr))
            {
                var m = Regex.Match(a.Value, @"^(.*)_(\d+)$");
                if (m.Success) run.Ids[m.Groups[1].Value] = Math.Max(run.Ids.GetValueOrDefault(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
            }

            var processName = DisplayName(body) ?? Stem(file);
            var rootItems = ClassOf(body) == Kind.Seq ? TakeVariables(run, body, isRoot: true) : new List<XElement> { body };
            var nodes = ProcessLevel(run, rootItems, processName);

            var process = Block(run, "ReparoProcess", processName);
            Copy(body, process, AnnotationAttr);
            process.Add(new XElement(R + "ReparoProcess.Variables", run.ProcessVars));
            process.Add(nodes);
            body.ReplaceWith(process);

            EnsureImports(root);
            rep.Add("WRAP", $"{file}: Reparo Process '{processName}' with {Count(process, "ReparoActivity")} Activities, {Count(process, "ReparoEvent")} Events, {Count(process, "ReparoSubprocess")} Subprocesses, {Count(process, "ReparoIf")} If, {Count(process, "ReparoForEach")} For Each, {Count(process, "ReparoWhile")} While, {Count(process, "ReparoSwitch")} Switch; {run.ProcessVars.Count} Variables.");
            rep.Add("FILL", "Names: every Activity and Event is named after the author's Sequence or UiPath activity" + (run.Generated > 0 ? $"; {run.Generated} names were made up and say so (\"(retrofit)\")." : "."));
            rep.Add("FILL", "Recoverable: left True everywhere. Turn it off where a Recovery must not run (an Activity after a point of no return, a screen that must not leave the machine).");
            var secretHints = process.Descendants(R + "ReparoEvent").Where(LooksSecret).Select(DisplayName).ToList();
            rep.Add("FILL", "Secret: never set by the tool; an Event that types secure text is secret already." + (secretHints.Count > 0 ? " Look at: " + string.Join(", ", secretHints.Select(n => $"'{n}'")) + "." : ""));
            if (root.Element(X + "Members") is { } members && members.Elements().Any())
                rep.Add("FILL", "Arguments are never sent to Reparo: " + string.Join(", ", members.Elements().Select(p => (string)p.Attribute("Name"))) + ". Declare a Variable that defaults from one to show it.");
            return rep;
        }

        // ---------------- what an element is ----------------

        static readonly Regex CardName = new("ApplicationCard|^NBrowser|^OpenApplication|^AttachWindow|^OpenBrowser|^AttachBrowser|^ElementScope|^BrowserScope|^WindowScope");
        static readonly HashSet<string> BodyProps = new() { "Body", "Then", "Else", "Try", "Finally", "Catches", "Default", "Activities", "Action", "Handler", "Do" };

        static Kind ClassOf(XElement e)
        {
            var n = e.Name.LocalName;
            if (e.Name.Namespace == A)
                switch (n)
                {
                    case "Sequence": return Kind.Seq;
                    case "If": return Kind.If;
                    case "While": case "DoWhile": return Kind.While;
                    case "ForEach": return Kind.ForEach;
                    case "Switch": return Kind.Switch;
                    case "TryCatch": return Kind.Wrapper;
                    case "Flowchart": case "StateMachine": case "Parallel": case "ParallelForEach": case "Pick": return Kind.Refused;
                }
            if (e.Name.Namespace == UI)
            {
                if (n is "InterruptibleWhile" or "InterruptibleDoWhile" or "DoWhile" or "While") return Kind.While;
                if (n.StartsWith("ForEach")) return Kind.ForEach;
                if (n == "RetryScope") return Kind.Wrapper;
                if (n == "InvokeWorkflowFile") return Kind.Invoke;
                if (n is "Break" or "Continue") return Kind.LoopJump;
                if (n is "ParallelForEach" or "Parallel") return Kind.Refused;
            }
            if (CardName.IsMatch(n)) return Kind.Scope;
            return HasBody(e) ? Kind.Scope : Kind.Leaf;
        }

        static bool HasBody(XElement e) =>
            e.Elements().Any(p => p.Name.LocalName.Contains('.') && (BodyProps.Contains(p.Name.LocalName.Split('.').Last()) || p.Elements().Any(k => k.Name.LocalName is "ActivityAction" or "ActivityFunc")));

        static bool IsUi(XElement e) =>
            e.Attribute("Selector") != null ||
            e.Elements().Any(p => p.Name.LocalName.EndsWith(".Target") || p.Name.LocalName.EndsWith(".Selector"));

        static readonly HashSet<string> NotActivities = new() { "Variable", "DelegateInArgument", "DelegateOutArgument", "ActivityAction", "ActivityFunc", "Catch", "InArgument", "OutArgument", "InOutArgument" };

        /// <summary>Whether an element is an activity: content of an activity, or held by a body property, an ActivityAction or a Catch.</summary>
        static bool IsActivity(XElement e)
        {
            if (e.Name.LocalName.Contains('.') || e.Name.Namespace == X || NotActivities.Contains(e.Name.LocalName)) return false;
            var p = e.Parent;
            if (p == null || p == e.Document?.Root) return p != null;
            if (p.Name.LocalName is "ActivityAction" or "ActivityFunc" or "Catch") return true;
            if (p.Name.LocalName.Contains('.')) return BodyProps.Contains(p.Name.LocalName.Split('.').Last()) && p.Parent != null && IsActivity(p.Parent) || p.Parent == e.Document?.Root;
            return IsActivity(p);
        }

        static IEnumerable<XElement> Inner(XElement e) => e.Descendants().Where(IsActivity);

        /// <summary>A UI unit: a UI leaf, or a Try Catch / Retry Scope holding one.</summary>
        static int UiCount(XElement e) => ClassOf(e) switch
        {
            Kind.Leaf => IsUi(e) ? 1 : 0,
            _ => Inner(e).Count(d => ClassOf(d) == Kind.Leaf && IsUi(d)),
        };

        /// <summary>What has to stand between Activities, not inside one: a UiPath scope (a card), or a Try Catch / Retry Scope around several UI activities.</summary>
        static bool MustLift(XElement e) => ClassOf(e) switch
        {
            Kind.Scope => true,
            Kind.Wrapper => UiCount(e) > 1 || Inner(e).Any(d => ClassOf(d) is Kind.Scope),
            _ => false,
        };

        static bool HoldsLift(XElement e) => Inner(e).Any(MustLift);

        /// <summary>The activity elements an activity holds as content (a Sequence's children).</summary>
        static IEnumerable<XElement> Children(XElement e) =>
            e.Elements().Where(k => !k.Name.LocalName.Contains('.') && k.Name.Namespace != X && k.Name.LocalName is not ("Variable" or "InArgument" or "OutArgument" or "InOutArgument"));

        static XElement Prop(XElement e, string prop) => e.Element(e.Name.Namespace + (e.Name.LocalName + "." + prop));

        /// <summary>The one activity inside a property element, through an ActivityAction if there is one.</summary>
        static XElement PropActivity(XElement e, string prop)
        {
            var p = Prop(e, prop);
            if (p == null) return null;
            var action = p.Elements().FirstOrDefault(k => k.Name.LocalName is "ActivityAction");
            return Children(action ?? p).FirstOrDefault();
        }

        static string DisplayName(XElement e) => (string)e.Attribute("DisplayName");
        static bool Transparent(XElement seq) => DisplayName(seq) is null or "" or "Sequence" or "Body" or "Then" or "Else" or "Do";
        static string Stem(string file) => System.IO.Path.GetFileNameWithoutExtension(file);
        static string Name(XElement e) => DisplayName(e) ?? e.Name.LocalName;
        static int Count(XElement e, string block) => e.Descendants(R + block).Count();

        // ---------------- Variables ----------------

        /// <summary>Hoists a Sequence's Variables onto the Process and returns its children, with an Assign in front for each Default that came from an inner scope.</summary>
        static List<XElement> TakeVariables(Run run, XElement seq, bool isRoot = false, bool inLoop = false)
        {
            var items = Children(seq).ToList();
            var vars = Prop(seq, "Variables");
            if (vars == null) return items;
            var assigns = new List<XElement>();
            foreach (var v in vars.Elements().ToList())
            {
                var name = (string)v.Attribute("Name");
                var type = (string)v.Attribute(X + "TypeArguments");
                var newName = Declare(run, name, type, Name(seq), items);
                var def = (string)v.Attribute("Default") ?? v.Element(v.Name.Namespace + "Variable.Default")?.Value;
                if (isRoot)
                {
                    var copy = new XElement(v);
                    copy.SetAttributeValue("Name", newName);
                    if (newName != null && !run.ProcessVars.Any(p => (string)p.Attribute("Name") == newName)) run.ProcessVars.Add(copy);
                    continue;
                }
                if (newName == null) continue; // merged with an existing Variable of the same type
                run.ProcessVars.Add(new XElement(A + "Variable", new XAttribute(X + "TypeArguments", type), new XAttribute("Name", newName)));
                if (def != null)
                {
                    assigns.Add(MakeAssign(run, newName, type, def.StartsWith("[") ? def : "[" + Literal(def, type) + "]", $"Default of {newName} (retrofit)"));
                    run.Report.Add("MOVE", $"Variable '{newName}' from '{Name(seq)}': its Default became an Assign at the start of '{Name(seq)}', so it's still set each time '{Name(seq)}' runs.");
                }
                else if (inLoop)
                    run.Report.Add("CHECK", $"Variable '{newName}' from '{Name(seq)}' inside a loop: on the Process it keeps its value from the pass before, where UiPath reset it on each pass.");
            }
            return assigns.Concat(items).ToList();
        }

        /// <summary>Adds a Variable to the Process unless one with that name and type is there; renames it on a type clash. Returns the name to declare, or null when merged.</summary>
        static string Declare(Run run, string name, string type, string from, List<XElement> scope)
        {
            var same = run.Vars.FirstOrDefault(v => v.Name == name);
            if (same == null) { run.Vars.Add(new Var { Name = name, Type = type, From = from }); return name; }
            if (same.Type == type)
            {
                run.Report.Add("MERGE", $"Variable '{name}' ({type}) is declared in '{same.From}' and '{from}': one Process Variable now.");
                return null;
            }
            var n = 2;
            while (run.Vars.Any(v => v.Name == name + "_" + n)) n++;
            var renamed = name + "_" + n;
            run.Vars.Add(new Var { Name = renamed, Type = type, From = from });
            foreach (var e in scope) Rename(e, name, renamed);
            run.Report.Add("RENAME", $"Variable '{name}' in '{from}' is {type}, but '{same.From}' declares it {same.Type}: renamed '{renamed}' inside '{from}'.");
            return renamed;
        }

        static void Rename(XElement e, string from, string to)
        {
            var re = new Regex($@"(?<![\w.""]){Regex.Escape(from)}(?!\w)");
            foreach (var x in e.DescendantsAndSelf())
            {
                foreach (var a in x.Attributes().Where(a => a.Value.StartsWith("[")))
                    a.Value = re.Replace(a.Value, to);
                foreach (var t in x.Nodes().OfType<XText>().Where(t => t.Value.TrimStart().StartsWith("[")))
                    t.Value = re.Replace(t.Value, to);
                if ((string)x.Attribute("Name") == from && x.Name.LocalName == "DelegateInArgument") x.SetAttributeValue("Name", to);
            }
        }

        static string Literal(string def, string type) => type == "x:String" ? "\"" + def.Replace("\"", "\"\"") + "\"" : def;

        static XElement MakeAssign(Run run, string to, string type, string valueExpr, string name) =>
            new(A + "Assign", new XAttribute("DisplayName", name), new XAttribute(IdRefAttr, NextId(run, "Assign")),
                new XElement(A + "Assign.To", new XElement(A + "OutArgument", new XAttribute(X + "TypeArguments", type), $"[{to}]")),
                new XElement(A + "Assign.Value", new XElement(A + "InArgument", new XAttribute(X + "TypeArguments", type), valueExpr)));

        // ---------------- blocks ----------------

        static string NextId(Run run, string kind)
        {
            var n = run.Ids.GetValueOrDefault(kind) + 1;
            run.Ids[kind] = n;
            return $"{kind}_{n}";
        }

        static XElement Block(Run run, string kind, string name) =>
            new(R + kind, new XAttribute("DisplayName", name), new XAttribute(IdRefAttr, NextId(run, kind)));

        static void Copy(XElement from, XElement to, XName attr) { if (from.Attribute(attr) is { } a) to.SetAttributeValue(attr, a.Value); }

        static string Made(Run run, string name) { run.Generated++; return name + " (retrofit)"; }

        // ---------------- between Activities: Process level ----------------

        static List<XElement> ProcessLevel(Run run, IEnumerable<XElement> items, string context, bool inLoop = false)
        {
            var nodes = new List<XElement>();
            var loose = new List<XElement>();
            void Flush()
            {
                if (loose.Count == 0) return;
                var act = Block(run, "ReparoActivity", Made(run, context + ": steps"));
                act.Add(ActivityLevel(run, loose, context, inLoop, false));
                nodes.Add(act);
                run.Report.Add("WRAP", $"{loose.Count} UiPath activities loose in '{context}' went into one Reparo Activity, '{DisplayName(act)}'.");
                loose.Clear();
            }

            foreach (var c in items)
            {
                switch (ClassOf(c))
                {
                    case Kind.Seq when Transparent(c):
                        Flush();
                        nodes.AddRange(ProcessLevel(run, TakeVariables(run, c, inLoop: inLoop), context, inLoop));
                        break;
                    case Kind.Seq when HoldsLift(c):
                        Flush();
                        run.Report.Add("MOVE", $"Sequence '{Name(c)}' holds a UiPath scope (a card), or a Try Catch or Retry Scope around several UI activities: its contents became Activities around it, and the Sequence is gone.");
                        nodes.AddRange(ProcessLevel(run, TakeVariables(run, c, inLoop: inLoop), Name(c), inLoop));
                        break;
                    case Kind.Seq:
                        Flush();
                        var act = Block(run, "ReparoActivity", Name(c));
                        Copy(c, act, AnnotationAttr);
                        act.Add(ActivityLevel(run, TakeVariables(run, c, inLoop: inLoop), Name(c), inLoop, true));
                        nodes.Add(act);
                        break;
                    case Kind.If:
                    case Kind.While:
                    case Kind.ForEach:
                    case Kind.Switch:
                        Flush();
                        nodes.AddRange(Flow(run, c, (xs, ctx, loop, _) => ProcessLevel(run, xs, ctx, loop), true, inLoop));
                        break;
                    case Kind.Scope:
                    case Kind.Wrapper when MustLift(c):
                        Flush();
                        nodes.Add(ScopeAround(run, c, inLoop));
                        break;
                    case Kind.Refused:
                        Flush();
                        nodes.Add(c);
                        run.Report.Add("REFUSE", $"'{Name(c)}' is a {c.Name.LocalName}: the blocks can't hold it. Left where it was; Studio marks it until it's rebuilt by hand.");
                        break;
                    default:
                        loose.Add(c);
                        break;
                }
            }
            Flush();
            return nodes;
        }

        /// <summary>A card, another UiPath scope, or a Try Catch / Retry Scope around several UI activities stays where it is, and its body is converted between Activities.
        /// A Try Catch's Catches and Finally stay as they are: they run once Reparo has given up.</summary>
        static XElement ScopeAround(Run run, XElement scope, bool inLoop)
        {
            var bodyProp = scope.Elements().FirstOrDefault(p => p.Name.LocalName.Contains('.') && !p.Name.LocalName.EndsWith(".Catches") && !p.Name.LocalName.EndsWith(".Finally") && !p.Name.LocalName.EndsWith(".Condition")
                && (BodyProps.Contains(p.Name.LocalName.Split('.').Last()) || p.Elements().Any(k => k.Name.LocalName is "ActivityAction" or "ActivityFunc")));
            var holder = bodyProp?.Elements().FirstOrDefault(k => k.Name.LocalName is "ActivityAction" or "ActivityFunc") ?? bodyProp;
            var inner = holder == null ? null : Children(holder).FirstOrDefault();
            if (inner == null) { run.Report.Add("CHECK", $"Scope '{Name(scope)}': no body found; left as it is."); return scope; }
            var items = ClassOf(inner) == Kind.Seq ? TakeVariables(run, inner, inLoop: inLoop) : new List<XElement> { inner };
            var nodes = ProcessLevel(run, items, Name(scope), inLoop);
            var seq = new XElement(A + "Sequence", new XAttribute("DisplayName", "Body"), new XAttribute(IdRefAttr, NextId(run, "Sequence")), nodes);
            inner.ReplaceWith(seq);
            run.Report.Add("WRAP", ClassOf(scope) == Kind.Wrapper
                ? $"'{Name(scope)}' ({scope.Name.LocalName}) wraps {UiCount(scope)} UI activities: kept around its Reparo Activities, so it acts once Reparo gives up." + (scope.Name.LocalName == "TryCatch" ? " Its Catches and Finally are unchanged." : "")
                : $"Scope '{Name(scope)}' kept around its Reparo Activities.");
            return scope;
        }

        // ---------------- inside an Activity: Events ----------------

        static List<XElement> ActivityLevel(Run run, IEnumerable<XElement> items, string group, bool inLoop, bool named)
        {
            var output = new List<XElement>();
            var pending = new List<XElement>();
            var ownEvents = new List<XElement>();

            XElement NewEvent(string name, IEnumerable<XElement> body)
            {
                var ev = Block(run, "ReparoEvent", name);
                var list = body.ToList();
                ev.Add(list.Count == 1 ? list[0] : new XElement(A + "Sequence", new XAttribute(IdRefAttr, NextId(run, "Sequence")), list));
                ownEvents.Add(ev);
                return ev;
            }
            void PendingAtBoundary(string why)
            {
                if (pending.Count == 0) return;
                var last = output.LastOrDefault();
                if (last != null && last.Name == R + "ReparoEvent") { Append(run, last, pending); run.Report.Add("JOIN", $"{Names(pending)} before {why} joined the Event before, '{DisplayName(last)}': no UI Event follows it in '{group}'."); }
                else { output.Add(NewEvent(Made(run, "Prepare " + why.Trim('\'')), pending)); run.Report.Add("JOIN", $"{Names(pending)} before {why}: no Event before or after in '{group}', so an Event of their own."); }
                pending.Clear();
            }

            foreach (var c in items)
            {
                var k = ClassOf(c);
                switch (k)
                {
                    case Kind.Seq:
                        var inner = ActivityLevel(run, TakeVariables(run, c, inLoop: inLoop), Transparent(c) ? group : Name(c), inLoop, !Transparent(c));
                        if (pending.Count > 0 && inner.FirstOrDefault() is { } first && first.Name == R + "ReparoEvent")
                        { Prepend(run, first, pending); pending.Clear(); }
                        else PendingAtBoundary($"'{Name(c)}'");
                        output.AddRange(inner);
                        break;
                    case Kind.If:
                    case Kind.While:
                    case Kind.ForEach:
                    case Kind.Switch:
                        PendingAtBoundary($"'{Name(c)}'");
                        output.AddRange(Flow(run, c, (xs, ctx, loop, nm) => ActivityLevel(run, xs, ctx, loop, nm), false, inLoop));
                        break;
                    case Kind.Invoke:
                        PendingAtBoundary($"'{Name(c)}'");
                        output.Add(Subprocess(run, c));
                        break;
                    case Kind.Scope:
                    case Kind.Refused:
                        PendingAtBoundary($"'{Name(c)}'");
                        output.Add(c);
                        run.Report.Add("REFUSE", k == Kind.Scope
                            ? $"'{Name(c)}' is a UiPath scope inside a branch or loop body that became Events: it can't sit inside a Reparo Activity. Left where it was; move it around the Activity by hand."
                            : $"'{Name(c)}' is a {c.Name.LocalName}: the blocks can't hold it. Left where it was; Studio marks it until it's rebuilt by hand.");
                        break;
                    case Kind.LoopJump:
                        pending.Add(c);
                        run.Report.Add("REFUSE", $"'{Name(c)}' ({c.Name.LocalName}) has no Reparo counterpart yet: it needs a UiPath loop around it, which is now a Reparo loop. Left in its Event; Studio marks it.");
                        break;
                    default:
                        var ui = UiCount(c);
                        if (k == Kind.Wrapper && Inner(c).Any(d => ClassOf(d) is not (Kind.Leaf or Kind.Seq or Kind.Wrapper)))
                            run.Report.Add("REFUSE", $"'{Name(c)}' ({c.Name.LocalName}) holds a condition, loop, scope or invoke: an Event's body can't. Left in its Event; Studio marks it until it's split by hand.");
                        if (ui == 0) { pending.Add(c); break; }
                        if (k == Kind.Wrapper && ui > 1)
                            run.Report.Add("CHECK", $"'{Name(c)}' ({c.Name.LocalName}) wraps {ui} UI activities inside an Activity: kept whole in one Event, which logs only the action that succeeds.");
                        var nameSrc = k == Kind.Wrapper ? c.Descendants().FirstOrDefault(d => !d.Name.LocalName.Contains('.') && ClassOf(d) == Kind.Leaf && IsUi(d)) ?? c : c;
                        output.Add(NewEvent(Name(nameSrc), pending.Append(c)));
                        pending.Clear();
                        break;
                }
            }
            if (pending.Count > 0)
            {
                var last = output.LastOrDefault(e => e.Name == R + "ReparoEvent");
                if (last != null && last == output.Last()) Append(run, last, pending);
                else output.Add(NewEvent(named ? group : Made(run, group + ": steps"), pending));
                pending.Clear();
            }
            // One Event out of a named Sequence: name it after the Sequence, the author's own name for the step.
            if (named && ownEvents.Count == 1 && output.Count == 1 && output[0] == ownEvents[0])
                ownEvents[0].SetAttributeValue("DisplayName", group);
            return output;
        }

        static string Names(IEnumerable<XElement> xs) => string.Join(", ", xs.Select(x => $"'{Name(x)}'"));

        static XElement EventBody(XElement ev) => ev.Elements().First(e => !e.Name.LocalName.Contains('.'));

        static void Append(Run run, XElement ev, List<XElement> xs)
        {
            var body = EventBody(ev);
            if (body.Name != A + "Sequence" || DisplayName(body) != null) { var s = new XElement(A + "Sequence", new XAttribute(IdRefAttr, NextId(run, "Sequence"))); body.ReplaceWith(s); s.Add(body); body = s; }
            body.Add(xs);
        }

        static void Prepend(Run run, XElement ev, List<XElement> xs)
        {
            var body = EventBody(ev);
            if (body.Name != A + "Sequence" || DisplayName(body) != null) { var s = new XElement(A + "Sequence", new XAttribute(IdRefAttr, NextId(run, "Sequence"))); body.ReplaceWith(s); s.Add(body); body = s; }
            body.AddFirst(xs);
        }

        static XElement Subprocess(Run run, XElement invoke)
        {
            var path = (string)invoke.Attribute("WorkflowFileName") ?? "";
            bool? has = path.StartsWith("[") ? null : run.HasProcess(path);
            var sub = Block(run, "ReparoSubprocess", Name(invoke));
            sub.SetAttributeValue("Instrumented", has == true ? "True" : "False");
            sub.Add(invoke);
            run.Report.Add("WRAP", has == null
                ? $"'{Name(invoke)}' → Reparo Subprocess; its path is an expression, so Instrumented is False until the author declares it."
                : $"'{Name(invoke)}' → Reparo Subprocess, Instrumented {has} ({path} {(has.Value ? "holds" : "holds no")} Reparo Process).");
            return sub;
        }

        // ---------------- control flow, at either level ----------------

        delegate List<XElement> Level(IEnumerable<XElement> items, string context, bool inLoop, bool named);

        static List<XElement> Arm(Run run, XElement holder, Level level, string context, bool inLoop)
        {
            if (holder == null) return new List<XElement>();
            var items = ClassOf(holder) == Kind.Seq ? TakeVariables(run, holder, inLoop: inLoop) : new List<XElement> { holder };
            var named = ClassOf(holder) == Kind.Seq && !Transparent(holder);
            return level(items, named ? Name(holder) : context, inLoop, named);
        }

        static IEnumerable<XElement> Flow(Run run, XElement c, Level level, bool processLevel, bool inLoop)
        {
            var name = Name(c);
            var before = new List<XElement>();
            XElement block;
            switch (ClassOf(c))
            {
                case Kind.If:
                    block = Block(run, "ReparoIf", name);
                    block.SetAttributeValue("Condition", (string)c.Attribute("Condition") ?? Prop(c, "Condition")?.Value);
                    var then = Arm(run, PropActivity(c, "Then"), level, name + ": Then", inLoop);
                    var els = Arm(run, PropActivity(c, "Else"), level, name + ": Else", inLoop);
                    if (then.Count > 0) block.Add(new XElement(R + "ReparoIf.Then", then));
                    if (els.Count > 0) block.Add(new XElement(R + "ReparoIf.Else", els));
                    break;
                case Kind.While:
                    block = Block(run, "ReparoWhile", name);
                    block.SetAttributeValue("Condition", (string)c.Attribute("Condition") ?? Prop(c, "Condition")?.Value);
                    var checkFirst = !c.Name.LocalName.Contains("DoWhile");
                    block.SetAttributeValue("CheckFirst", checkFirst ? "True" : "False");
                    var whileBody = PropActivity(c, "Body") ?? Children(c).FirstOrDefault();
                    block.Add(Arm(run, whileBody, level, name, true));
                    run.Report.Add("WRAP", $"'{name}' ({c.Name.LocalName}) → Reparo While, checking {(checkFirst ? "before" : "after")} each pass.");
                    break;
                case Kind.Switch:
                    block = Block(run, "ReparoSwitch", name);
                    var t = (string)c.Attribute(X + "TypeArguments");
                    block.SetAttributeValue(X + "TypeArguments", t);
                    block.SetAttributeValue("Expression", (string)c.Attribute("Expression") ?? Prop(c, "Expression")?.Value);
                    foreach (var kase in Children(c).Where(k => k.Attribute(X + "Key") != null))
                    {
                        var key = (string)kase.Attribute(X + "Key");
                        kase.Attribute(X + "Key").Remove();
                        var rc = new XElement(R + "ReparoCase", new XAttribute(X + "TypeArguments", t), new XAttribute("Value", key));
                        rc.Add(Arm(run, kase, level, $"{name}: {key}", inLoop));
                        block.Add(rc);
                    }
                    var def = PropActivity(c, "Default");
                    if (def != null) block.Add(new XElement(R + "ReparoSwitch.Default", Arm(run, def, level, name + ": Default", inLoop)));
                    run.Report.Add("WRAP", $"'{name}' (Switch) → Reparo Switch with {block.Elements(R + "ReparoCase").Count()} cases{(def != null ? " and a Default" : "")}.");
                    break;
                default: // ForEach
                    block = Block(run, "ReparoForEach", name);
                    var action = Prop(c, "Body")?.Element(A + "ActivityAction");
                    var arg = action?.Element(A + "ActivityAction.Argument")?.Element(A + "DelegateInArgument");
                    var itemType = (string)arg?.Attribute(X + "TypeArguments") ?? (string)c.Attribute(X + "TypeArguments") ?? "x:Object";
                    var itemName = (string)arg?.Attribute("Name") ?? "item";
                    var body = action == null ? null : Children(action).FirstOrDefault();
                    var bodyItems = body == null ? new List<XElement>() : new List<XElement> { body };
                    var declared = Declare(run, itemName, itemType, name, bodyItems) ?? itemName;
                    if (!run.ProcessVars.Any(v => (string)v.Attribute("Name") == declared))
                        run.ProcessVars.Add(new XElement(A + "Variable", new XAttribute(X + "TypeArguments", itemType), new XAttribute("Name", declared)));
                    var values = (string)c.Attribute("Values") ?? (string)c.Attribute("DataTable") ?? Prop(c, "Values")?.Value ?? Prop(c, "DataTable")?.Value;
                    var bare = values == null ? null : Regex.Match(values, @"^\[\s*(\w+)\s*\]$");
                    string over;
                    if (c.Name.LocalName == "ForEachRow")
                    {
                        over = declared + "_rows";
                        run.ProcessVars.Add(new XElement(A + "Variable", new XAttribute(X + "TypeArguments", "scg:List(sd:DataRow)"), new XAttribute("Name", over)));
                        before.Add(MakeAssign(run, over, "scg:List(sd:DataRow)", $"[{values?.Trim('[', ']')}.AsEnumerable().ToList()]", $"List the rows of {name} (retrofit)"));
                        run.Report.Add("CHECK", $"'{name}' (For Each Row) → Reparo For Each over a new list Variable '{over}'; a DataRow can't be carried to Reparo, so '{declared}' is kept live and Studio warns.");
                    }
                    else if (bare is { Success: true } && run.Vars.Any(v => v.Name == bare.Groups[1].Value))
                        over = bare.Groups[1].Value;
                    else
                    {
                        over = declared + "_list";
                        run.Vars.Add(new Var { Name = over, Type = $"scg:List({itemType})", From = name });
                        run.ProcessVars.Add(new XElement(A + "Variable", new XAttribute(X + "TypeArguments", $"scg:List({itemType})"), new XAttribute("Name", over)));
                        before.Add(MakeAssign(run, over, $"scg:List({itemType})", $"[({values?.Trim('[', ']')}).ToList()]", $"List the items of {name} (retrofit)"));
                        run.Report.Add("MOVE", $"'{name}' loops over an expression ({values}): a Variable '{over}' now holds the list, set just before the loop.");
                    }
                    block.SetAttributeValue("Over", over);
                    block.SetAttributeValue("Item", declared);
                    if ((c.Attribute("CurrentIndex") is { } ci && ci.Value != "{x:Null}") || Prop(c, "CurrentIndex") != null)
                        run.Report.Add("CHECK", $"'{name}' used UiPath's index output, which Reparo For Each doesn't have: count the passes in a Variable.");
                    block.Add(Arm(run, body, level, name, true));
                    break;
            }
            Copy(c, block, AnnotationAttr);
            var result = new List<XElement>();
            if (before.Count > 0)
            {
                // The list Assign goes in an Event of its own just before the loop (in an Activity of its own between Activities).
                var ev = Block(run, "ReparoEvent", Made(run, "Prepare " + name));
                ev.Add(before.Count == 1 ? before[0] : new XElement(A + "Sequence", before));
                if (processLevel) { var act = Block(run, "ReparoActivity", Made(run, "Prepare " + name)); act.Add(ev); result.Add(act); }
                else result.Add(ev);
            }
            result.Add(block);
            return result;
        }

        static bool LooksSecret(XElement ev) =>
            ev.Descendants().Any(d => Regex.IsMatch(d.Name.LocalName, "Type") && Regex.IsMatch(string.Join(" ", d.DescendantsAndSelf().Attributes().Select(a => a.Value)), "pass|pwd|pin\\b|secret|token|otp", RegexOptions.IgnoreCase));

        static void EnsureImports(XElement root)
        {
            if (root.Attribute(XNamespace.Xmlns + "r") == null && !root.Attributes().Any(a => a.IsNamespaceDeclaration && a.Value == R.NamespaceName))
                root.Add(new XAttribute(XNamespace.Xmlns + "r", R.NamespaceName));
            var nsCol = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "TextExpression.NamespacesForImplementation")?.Elements().FirstOrDefault();
            if (nsCol != null && !nsCol.Elements().Any(e => e.Value == "Reparo.UiPathBridge")) nsCol.Add(new XElement(X + "String", "Reparo.UiPathBridge"));
            var refCol = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "TextExpression.ReferencesForImplementation")?.Elements().FirstOrDefault();
            if (refCol != null && !refCol.Elements().Any(e => e.Value == "Reparo.UiPathBridge.Activities")) refCol.Add(new XElement(A + "AssemblyReference", "Reparo.UiPathBridge.Activities"));
            if (root.Attribute(XNamespace.Xmlns + "sd") == null && root.Descendants().Attributes(X + "TypeArguments").Any(a => a.Value.Contains("sd:DataRow")))
                root.Add(new XAttribute(XNamespace.Xmlns + "sd", "clr-namespace:System.Data;assembly=System.Data.Common"));
        }
    }
}
