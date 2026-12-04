using System.Activities;
using System.Collections.ObjectModel;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

public abstract class ReparoContainer : ReparoBlock
{
    public Collection<Activity> Body { get; } = new();

    internal override Shape Shape => Shape.Sequence;

    internal override IReadOnlyList<IEnumerable<Activity>> Arms => new[] { Body };

    private protected override Activity? ChildAfter(Activity? ended) =>
        Body.ElementAtOrDefault(ended is null ? 0 : Body.IndexOf(ended) + 1);
}
