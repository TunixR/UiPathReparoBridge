using System.Activities;
using System.Activities.Presentation.Model;
using System.Windows;
using System.Windows.Media;

namespace Reparo.UiPathBridge.Activities;

internal class ReparoTaskDesigner : BlockDesigner
{
    public ReparoTaskDesigner()
        : this("T", Color.FromRgb(0x2E, 0x8B, 0x3E), "Drop one action here. A Sequence holds the checks around it too")
    {
    }

    private protected ReparoTaskDesigner(string letters, Color color, string hint)
        : base(letters, color) => BodyHint = hint;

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
