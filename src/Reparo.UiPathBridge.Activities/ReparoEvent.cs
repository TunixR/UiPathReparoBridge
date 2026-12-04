using System.Activities;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

public sealed class ReparoEvent : ReparoBlock
{
    public Activity? Body { get; set; }

    internal override Shape Shape => Shape.Event;

    internal override IReadOnlyList<IEnumerable<Activity>> Arms => Array.Empty<IEnumerable<Activity>>();

    private protected override Activity? ChildAfter(Activity? ended) => ended is null ? Body : null;
}
