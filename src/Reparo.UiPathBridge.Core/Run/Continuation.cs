using System.Collections;

namespace Reparo.UiPathBridge.Core;

internal static class Continuation
{
    /// <summary>
    /// Checks Reparo's answer against the Process and works out the Variables the run goes on with: the failing
    /// Event's start values, with what Reparo returned over them and each loop's item bound again from its list. The
    /// target is null when Reparo finished the Process.
    /// </summary>
    public static (EventPass? Target, IReadOnlyDictionary<string, object?> Variables, string? Rejection) Of(BlockDefinition process, Done done, VariablesSnapshot snapshot)
    {
        var none = new Dictionary<string, object?>();
        if (done.ProcessFinished)
        {
            return (null, none, null);
        }

        if (done.EventId is null)
        {
            return (null, none, "it names no Event");
        }

        var path = process.PathTo(done.EventId);
        if (path is null || !process.Events.Any(block => block.Id == done.EventId))
        {
            return (null, none, "it names an Event this Process doesn't have");
        }

        var loops = path.Loops().ToList();
        if (done.LoopIteration.Count != loops.Count)
        {
            return (null, none, $"it gives {done.LoopIteration.Count} loop passes for an Event inside {loops.Count} loops");
        }

        var (resumed, rejection) = snapshot.ResumeWith(done.Variables);
        if (resumed is null)
        {
            return (null, none, rejection);
        }

        var passes = loops.Zip(done.LoopIteration, (loop, pass) => (Loop: loop, Pass: pass)).ToList();
        if (passes.Select(each => PassRejection(each.Loop, each.Pass, resumed)).FirstOrDefault(rejected => rejected is not null) is { } outOfRange)
        {
            return (null, none, outOfRange);
        }

        var variables = new Dictionary<string, object?>(resumed);
        foreach (var (loop, pass) in passes)
        {
            if (loop.ForEach is { } forEach && variables.GetValueOrDefault(forEach.Over) is IList items && variables.ContainsKey(forEach.Item))
            {
                variables[forEach.Item] = items[pass];
            }
        }

        return (new EventPass(done.EventId, done.LoopIteration), variables, null);
    }

    // A list that isn't one of the Variables is left to the loop, which fails on it as a Process bug.
    private static string? PassRejection(BlockDefinition loop, int pass, IReadOnlyDictionary<string, object?> variables)
    {
        if (pass < 0)
        {
            return $"it names pass {pass} of loop '{loop.Name}'";
        }

        if (loop.ForEach is not { } forEach || variables.GetValueOrDefault(forEach.Over) is not IList items)
        {
            return null;
        }

        return pass >= items.Count ? $"it names pass {pass} of loop '{loop.Name}', but {forEach.Over} has {items.Count} items" : null;
    }
}
