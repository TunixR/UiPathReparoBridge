using System.Xml.Linq;

namespace Reparo.UiPathBridge.Core;

internal static class BpmnModel
{
    private const string Start = "process-start";
    private const string End = "process-end";
    private static readonly XNamespace Bpmn = "http://www.omg.org/spec/BPMN/20100524/MODEL";

    public static string Of(BlockDefinition process)
    {
        var events = process.Blocks.Where(block => block.Shape == Shape.Event).ToList();
        var nodes = events.Select(block => block.Id).Prepend(Start).Append(End).ToList();
        return new XElement(
            Bpmn + "definitions",
            new XAttribute("id", "bpmn-definitions"),
            new XAttribute("targetNamespace", "urn:reparo-uipath-bridge:process"),
            new XElement(
                Bpmn + "process",
                new XAttribute("id", "bpmn-process"),
                new XAttribute("name", process.Name),
                new XAttribute("isExecutable", false),
                new XElement(Bpmn + "startEvent", new XAttribute("id", Start)),
                events.Select(block => new XElement(Bpmn + "task", new XAttribute("id", block.Id), new XAttribute("name", block.Name))),
                new XElement(Bpmn + "endEvent", new XAttribute("id", End)),
                nodes.Zip(nodes.Skip(1), FlowBetween))).ToString();
    }

    private static XElement FlowBetween(string source, string target) =>
        new(
            Bpmn + "sequenceFlow",
            new XAttribute("id", $"flow-from-{source}"),
            new XAttribute("sourceRef", source),
            new XAttribute("targetRef", target));
}
