using System.Xml.Linq;

namespace Reparo.UiPathBridge.Core.Tests;

public class XamlUiPathActivityTests
{
    private const string Namespaces = @"xmlns='http://schemas.microsoft.com/netfx/2009/xaml/activities'
        xmlns:mca='clr-namespace:Microsoft.CSharp.Activities;assembly=System.Activities'
        xmlns:mva='clr-namespace:Microsoft.VisualBasic.Activities;assembly=System.Activities'
        xmlns:ui='http://schemas.uipath.com/workflow/activities'
        xmlns:uix='http://schemas.uipath.com/workflow/activities/uix'
        xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";

    public static TheoryData<string, string?> Texts => new()
    {
        { "<uix:NTypeInto Text='Over budget' />", "Over budget" },
        { "<uix:NTypeInto Text='' />", "" },
        { "<uix:NTypeInto Text='[reason]' />", "reason" },
        { "<uix:NTypeInto Text='{}{Enter}' />", "{Enter}" },
        { "<uix:NTypeInto Text='{x:Null}' />", null },
        { "<uix:NTypeInto />", null },
        { "<uix:NTypeInto><uix:NTypeInto.Text><InArgument x:TypeArguments='x:String'>[reason]</InArgument></uix:NTypeInto.Text></uix:NTypeInto>", "reason" },
        { "<uix:NTypeInto><uix:NTypeInto.Text><InArgument x:TypeArguments='x:String'><mca:CSharpValue x:TypeArguments='x:String'>reason</mca:CSharpValue></InArgument></uix:NTypeInto.Text></uix:NTypeInto>", "reason" },
        { "<uix:NTypeInto><uix:NTypeInto.Text><InArgument x:TypeArguments='x:String'><mva:VisualBasicValue x:TypeArguments='x:String' ExpressionText='reason' /></InArgument></uix:NTypeInto.Text></uix:NTypeInto>", "reason" },
        { "<uix:NTypeInto><uix:NTypeInto.Text><InArgument x:TypeArguments='x:String'><Literal x:TypeArguments='x:String' Value='[draft]' /></InArgument></uix:NTypeInto.Text></uix:NTypeInto>", "[draft]" },
        { "<uix:NTypeInto><uix:NTypeInto.Text><InArgument x:TypeArguments='x:String' /></uix:NTypeInto.Text></uix:NTypeInto>", null },
        { "<uix:NTypeInto><uix:NTypeInto.Text><x:Null /></uix:NTypeInto.Text></uix:NTypeInto>", null },
    };

    [Theory]
    [MemberData(nameof(Texts))]
    public void APropertysTextIsItsValueOrTheExpressionsOwnText(string xaml, string? text)
    {
        var activity = In(xaml);

        Assert.Equal(text, activity.TextOf("Text"));
        Assert.Equal(text is not null, activity.IsSet("Text"));
    }

    public static TheoryData<string, UiTarget?> Targets => new()
    {
        {
            "<uix:NClick><uix:NClick.Target><uix:TargetAnchorable FriendlyName=\"'Approve'\" Text='[OK]' ScopeSelectorArgument='&lt;wnd title=&quot;Requests&quot; /&gt;' FullSelectorArgument='[selector]' /></uix:NClick.Target></uix:NClick>",
            new ModernTarget("'Approve'", "[OK]", "<wnd title=\"Requests\" />selector")
        },
        { "<ui:Click><ui:Click.Target><ui:Target Selector='&lt;ctrl name=&quot;Approve&quot; /&gt;' /></ui:Click.Target></ui:Click>", new ClassicTarget("<ctrl name=\"Approve\" />") },
        { "<uix:NClick><uix:NClick.Target><x:Null /></uix:NClick.Target></uix:NClick>", null },
        { "<ui:InvokeWorkflowFile><ui:InvokeWorkflowFile.Target><ui:Elsewhere /></ui:InvokeWorkflowFile.Target></ui:InvokeWorkflowFile>", null },
        { "<Assign />", null },
    };

    [Theory]
    [MemberData(nameof(Targets))]
    public void TheTargetIsTheUiElementThePropertyDescribes(string xaml, UiTarget? target) => Assert.Equal(target, In(xaml).Target);

    private static XamlUiPathActivity In(string xaml) => new(XElement.Parse($"<Activity {Namespaces}>{xaml}</Activity>").Elements().Single());
}
