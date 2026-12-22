using System.Activities;
using System.Activities.Presentation.Model;
using System.Windows;
using System.Windows.Media;

namespace Reparo.UiPathBridge.Activities;

internal class ReparoTaskDesigner : BlockDesigner
{
    public ReparoTaskDesigner()
        : this(new BlockIcon(Color.FromRgb(0x2B, 0x86, 0x47))
            .Fill("M4,1 H12 A3,3 0 0 1 15,4 V12 A3,3 0 0 1 12,15 H4 A3,3 0 0 1 1,12 V4 A3,3 0 0 1 4,1 Z")
            .Line("M4.25,8.25 L7,11 L11.75,5.25", Colors.White),
            "Drop one action here. A Sequence holds the checks around it too")
    {
    }

    private protected ReparoTaskDesigner(BlockIcon icon, string hint)
        : base(icon) => BodyHint = hint;

    private string BodyHint { get; }

    private protected override IEnumerable<UIElement> Parts() => new[] { ZoneForOne(ModelItem, nameof(ReparoTask.Body), BodyHint) };

    private protected override IEnumerable<Badge> Badges()
    {
        var task = (ReparoTask)Block;
        if (task.Secret)
        {
            yield return new Badge("Secret", Badge.Attention);
        }
        else if (task.Body is not null && Model.Find(ModelItem.Properties[nameof(ReparoTask.Body)].Value, typeof(Activity)).Any(TypesSecureText))
        {
            yield return new Badge("Secret: types secure text", Badge.Attention);
        }

        foreach (var badge in RecoverableBadge(task.Recoverable))
        {
            yield return badge;
        }
    }

    // Not HoldsSecret: it has Workflow write into activities that Studio is validating.
    private static bool TypesSecureText(ModelItem activity) => ReparoTask.ItselfTypesSecureText((Activity)activity.GetCurrentValue());
}
