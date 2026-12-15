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

        public void Connect(List<Exit> exits, string target) => Flows.AddRange(exits.Select(exit => (exit.FromNode, target, exit.FlowName)));

        public List<Exit> Sequence(IEnumerable<BlockDefinition> blocks, List<Exit> exits)
        {
            foreach (var block in blocks)
            {
                exits = block.Shape switch
                {
                    Shape.Sequence => Sequence(block.Children, exits),
                    Shape.Choice => Choice(block, exits),
                    Shape.ForEach => ForEach(block, exits),
                    Shape.While => While(block, exits),
                    Shape.DoWhile => DoWhile(block, exits),
                    Shape.Event => Task(block, exits),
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

        private List<Exit> Task(BlockDefinition block, List<Exit> exits)
        {
            Nodes.Add(new XElement(Bpmn + "task", new XAttribute("id", block.Id), new XAttribute("name", block.Name)));
            Connect(exits, block.Id);
            return new() { new(block.Id) };
        }

        private List<Exit> Choice(BlockDefinition block, List<Exit> exits)
        {
            var join = $"{block.Id}_join";
            Gateway(block.Id, block.Name);
            Connect(exits, block.Id);
            var armExits = new List<Exit>();
            foreach (var arm in block.Arms)
            {
                armExits.AddRange(Sequence(arm.Blocks, new() { new(block.Id, arm.Label) }));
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
            var bodyExits = Sequence(block.Children, new() { new(block.Id) });
            Gateway(next);
            Connect(bodyExits, next);
            Flows.Add((next, block.Id, $"next {forEach.Item}"));
            return new() { new(next, $"all {forEach.Over} done") };
        }

        private List<Exit> While(BlockDefinition block, List<Exit> exits)
        {
            var test = $"{block.Id}_test";
            Gateway(block.Id, block.Name);
            Connect(exits, block.Id);
            Gateway(test);
            Flows.Add((block.Id, test, null));
            Connect(Sequence(block.Children, new() { new(test, "next pass") }), block.Id);
            return new() { new(test, "done") };
        }

        private List<Exit> DoWhile(BlockDefinition block, List<Exit> exits)
        {
            var next = $"{block.Id}_next";
            Gateway(block.Id, block.Name);
            Connect(exits, block.Id);
            var bodyExits = Sequence(block.Children, new() { new(block.Id) });
            Gateway(next);
            Connect(bodyExits, next);
            Flows.Add((next, block.Id, "next pass"));
            return new() { new(next, "done") };
        }

        private void Gateway(string id, string? name = null) =>
            Nodes.Add(new XElement(Bpmn + "exclusiveGateway", new XAttribute("id", id), name is null ? null : new XAttribute("name", name)));
    }
}
