using System.Xml.Linq;

namespace Reparo.UiPathBridge.Core;

internal static class BpmnModel
{
    private const string Start = "process-start";
    private const string End = "process-end";
    private static readonly XNamespace Bpmn = "http://www.omg.org/spec/BPMN/20100524/MODEL";

    public static string Of(BlockDefinition process)
    {
        var graph = new Graph();
        graph.Nodes.Add(new XElement(Bpmn + "startEvent", new XAttribute("id", Start)));
        var exits = graph.Sequence(process.Children, new() { new(Start) });
        graph.Nodes.Add(new XElement(Bpmn + "endEvent", new XAttribute("id", End)));
        graph.Connect(exits, End);
        return new XElement(
            Bpmn + "definitions",
            new XAttribute("id", "bpmn-definitions"),
            new XAttribute("targetNamespace", "urn:reparo-uipath-bridge:process"),
            new XElement(
                Bpmn + "process",
                new XAttribute("id", "bpmn-process"),
                new XAttribute("name", process.Name),
                new XAttribute("isExecutable", false),
                graph.Nodes.Select(graph.WithDirection),
                graph.Flows.Select(FlowElement))).ToString();
    }

    private static XElement FlowElement((string Source, string Target, string? Name) flow, int index) =>
        new(
            Bpmn + "sequenceFlow",
            new XAttribute("id", $"flow-{index + 1}"),
            new XAttribute("sourceRef", flow.Source),
            new XAttribute("targetRef", flow.Target),
            flow.Name is null ? null : new XAttribute("name", flow.Name));

    private sealed record Exit(string FromNode, string? FlowName = null);

    private sealed class Graph
    {
        public List<XElement> Nodes { get; } = new();

        public List<(string Source, string Target, string? Name)> Flows { get; } = new();

        private Stack<(BlockDefinition Loop, string NextCheck, List<Exit> Breaks)> Loops { get; } = new();

        public void Connect(List<Exit> exits, string target) => Flows.AddRange(exits.Select(exit => (exit.FromNode, target, exit.FlowName)));

        public List<Exit> Sequence(IEnumerable<BlockDefinition> blocks, List<Exit> exits)
        {
            foreach (var block in blocks)
            {
                exits = block.Shape switch
                {
                    Shape.Sequence => Sequence(block.Children, exits),
                    Shape.Choice => Choice(block, exits),
                    Shape.Switch => Choice(block, exits, otherwise: "otherwise"),
                    Shape.ForEach => ForEach(block, exits),
                    Shape.While => While(block, exits),
                    Shape.DoWhile => DoWhile(block, exits),
                    Shape.Task when block.Invocation is { WrittenStem: var stem } => Task(block, exits, "callActivity", stem is null ? null : new XAttribute("calledElement", stem)),
                    Shape.Task => Task(block, exits, "task"),
                    Shape.Break => Break(exits),
                    Shape.Continue => Continue(exits),
                };
            }

            return exits;
        }

        public XElement WithDirection(XElement node)
        {
            if (node.Name.LocalName != "exclusiveGateway")
            {
                return node;
            }

            var id = (string)node.Attribute("id")!;
            var several = (In: Flows.Count(flow => flow.Target == id) > 1, Out: Flows.Count(flow => flow.Source == id) > 1);
            node.SetAttributeValue("gatewayDirection", several switch
            {
                (true, true) => "Mixed",
                (true, false) => "Converging",
                (false, true) => "Diverging",
                (false, false) => "Unspecified",
            });
            return node;
        }

        private List<Exit> Task(BlockDefinition block, List<Exit> exits, string element, XAttribute? called = null)
        {
            Nodes.Add(new XElement(Bpmn + element, new XAttribute("id", block.Id), new XAttribute("name", block.Name), called));
            Connect(exits, block.Id);
            return new() { new(block.Id) };
        }

        private List<Exit> Choice(BlockDefinition block, List<Exit> exits, string? otherwise = null)
        {
            var join = $"{block.Id}_join";
            Gateway(block.Id, block.Name);
            Connect(exits, block.Id);
            var armExits = new List<Exit>();
            for (var index = 0; index < block.Arms.Count; index++)
            {
                var arm = block.Arms[index];
                var label = otherwise is not null && index == block.Arms.Count - 1 && arm.Blocks.Count == 0 ? otherwise : arm.Label;
                armExits.AddRange(Sequence(arm.Blocks, new() { new(block.Id, label) }));
            }

            var everyArmJumps = armExits.Count == 0;
            if (everyArmJumps)
            {
                return armExits;
            }

            Gateway(join);
            Connect(armExits, join);
            return new() { new(join) };
        }

        private List<Exit> ForEach(BlockDefinition block, List<Exit> exits)
        {
            var forEach = block.ForEach!;
            var next = $"{block.Id}_next";
            Gateway(block.Id, $"For each {forEach.Item} in {forEach.Over}");
            Connect(exits, block.Id);
            var (bodyExits, breaks) = Body(block, next, new() { new(block.Id) });
            Gateway(next);
            Connect(bodyExits, next);
            Flows.Add((next, block.Id, $"next {forEach.Item}"));
            return Exit(block, new() { new(next, $"all {forEach.Over} done") }, breaks);
        }

        private List<Exit> While(BlockDefinition block, List<Exit> exits)
        {
            var test = $"{block.Id}_test";
            Gateway(block.Id, block.Name);
            Connect(exits, block.Id);
            Gateway(test);
            Flows.Add((block.Id, test, null));
            var (bodyExits, breaks) = Body(block, block.Id, new() { new(test, "next pass") });
            Connect(bodyExits, block.Id);
            return Exit(block, new() { new(test, "done") }, breaks);
        }

        private List<Exit> DoWhile(BlockDefinition block, List<Exit> exits)
        {
            var next = $"{block.Id}_next";
            Gateway(block.Id, block.Name);
            Connect(exits, block.Id);
            var (bodyExits, breaks) = Body(block, next, new() { new(block.Id) });
            Gateway(next);
            Connect(bodyExits, next);
            Flows.Add((next, block.Id, "next pass"));
            return Exit(block, new() { new(next, "done") }, breaks);
        }

        // A Continue flows to the gateway the loop already returns from, so Reparo finds one loop and not two.
        private (List<Exit> Exits, List<Exit> Breaks) Body(BlockDefinition loop, string nextCheck, List<Exit> exits)
        {
            Loops.Push((loop, nextCheck, new()));
            var bodyExits = Sequence(loop.Children, exits);
            return (bodyExits, Loops.Pop().Breaks);
        }

        private List<Exit> Exit(BlockDefinition loop, List<Exit> exits, List<Exit> breaks)
        {
            if (breaks.Count == 0)
            {
                return exits;
            }

            var exit = $"{loop.Id}_exit";
            Gateway(exit);
            Connect(exits.Concat(breaks).ToList(), exit);
            return new() { new(exit) };
        }

        // A workflow file may hold a Break or Continue outside every loop, and the run fails on it only if it gets there.
        private List<Exit> Break(List<Exit> exits)
        {
            if (Loops.TryPeek(out var loop))
            {
                loop.Breaks.AddRange(exits.Select(exit => exit with { FlowName = Jump(exit, "break") }));
            }

            return new();
        }

        private List<Exit> Continue(List<Exit> exits)
        {
            if (Loops.TryPeek(out var loop))
            {
                Flows.AddRange(exits.Select(exit => (exit.FromNode, loop.NextCheck, (string?)Jump(exit, "continue"))));
            }

            return new();
        }

        private static string Jump(Exit exit, string jump) => exit.FlowName is null ? jump : $"{exit.FlowName}: {jump}";

        private void Gateway(string id, string? name = null) =>
            Nodes.Add(new XElement(Bpmn + "exclusiveGateway", new XAttribute("id", id), name is null ? null : new XAttribute("name", name)));
    }
}
