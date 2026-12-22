using System.Xml.Linq;

namespace Reparo.UiPathBridge.Core.Tests;

// The backend's reading of loops in a bpmn model (agent_tools/process_model.py): a loop is the natural loop of a
// back-edge found by a depth-first search from the start, and loops with the same head are one loop.
internal static class ReparosLoops
{
    private static readonly XNamespace Bpmn = "http://www.omg.org/spec/BPMN/20100524/MODEL";

    public static Dictionary<string, int> AroundEachTask(string model)
    {
        var process = XElement.Parse(model).Element(Bpmn + "process")!;
        var flows = process.Elements(Bpmn + "sequenceFlow").Select(flow => (Source: (string)flow.Attribute("sourceRef")!, Target: (string)flow.Attribute("targetRef")!)).ToList();
        var successors = flows.ToLookup(flow => flow.Source, flow => flow.Target);
        var predecessors = flows.ToLookup(flow => flow.Target, flow => flow.Source);
        var bodies = new Dictionary<string, HashSet<string>>();
        var start = (string)process.Element(Bpmn + "startEvent")!.Attribute("id")!;
        foreach (var (tail, head) in BackEdges(start, successors))
        {
            var body = bodies.TryGetValue(head, out var found) ? found : bodies[head] = new() { head };
            var pending = new Stack<string>(new[] { tail });
            while (pending.TryPop(out var node))
            {
                if (body.Add(node))
                {
                    foreach (var before in predecessors[node])
                    {
                        pending.Push(before);
                    }
                }
            }
        }

        return process.Elements().Where(node => node.Name == Bpmn + "task" || node.Name == Bpmn + "callActivity").Select(task => (string)task.Attribute("id")!)
            .ToDictionary(task => task, task => bodies.Values.Count(body => body.Contains(task)));
    }

    private static List<(string Tail, string Head)> BackEdges(string start, ILookup<string, string> successors)
    {
        var backEdges = new List<(string, string)>();
        var visited = new HashSet<string>();
        var onPath = new HashSet<string>();
        Visit(start);
        return backEdges;

        void Visit(string node)
        {
            visited.Add(node);
            onPath.Add(node);
            foreach (var next in successors[node])
            {
                if (onPath.Contains(next))
                {
                    backEdges.Add((node, next));
                }
                else if (!visited.Contains(next))
                {
                    Visit(next);
                }
            }

            onPath.Remove(node);
        }
    }
}
