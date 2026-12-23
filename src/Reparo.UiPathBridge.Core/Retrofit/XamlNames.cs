using System.Xml.Linq;

namespace Reparo.UiPathBridge.Core;

internal static class XamlNames
{
    public static readonly XNamespace Activities = "http://schemas.microsoft.com/netfx/2009/xaml/activities";
    public static readonly XNamespace Blocks = "clr-namespace:Reparo.UiPathBridge.Activities;assembly=Reparo.UiPathBridge.Activities";
    public static readonly XNamespace CSharp = "clr-namespace:Microsoft.CSharp.Activities;assembly=System.Activities";
    public static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    public static readonly XName Annotation = Presentation + "Annotation.AnnotationText";
    public static readonly XName IdRef = Presentation + "WorkflowViewState.IdRef";
    public static readonly XName ExpressionEditor = Presentation + "ExpressionActivityEditor.ExpressionActivityEditor";
    public static readonly XName Key = Xaml + "Key";
    public static readonly XName TypeArguments = Xaml + "TypeArguments";
    public static readonly XName Sequence = Activities + "Sequence";
    public static readonly XName Variable = Activities + "Variable";
    public static readonly XName ActivityAction = Activities + "ActivityAction";
    public static readonly XName ActivityFunc = Activities + "ActivityFunc";
    public static readonly XName DelegateInArgument = Activities + "DelegateInArgument";
    public static readonly XName InArgument = Activities + "InArgument";
    public static readonly XName OutArgument = Activities + "OutArgument";

    public const string DisplayName = "DisplayName";
    public const string Variables = "Variables";
    public const string CurrentIndex = "CurrentIndex";
    public const string MadeUp = "(retrofit)";

    private static XNamespace Presentation => "http://schemas.microsoft.com/netfx/2010/xaml/activities/presentation";
}
