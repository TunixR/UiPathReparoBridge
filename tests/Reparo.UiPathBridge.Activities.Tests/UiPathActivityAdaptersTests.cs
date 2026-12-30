using System.Activities.Statements;
using System.Collections.Immutable;
using System.Windows.Markup;
using System.Xaml;
using System.Xml.Linq;
using Reparo.UiPathBridge.Core;

[assembly: XmlnsDefinition("http://schemas.uipath.com/workflow/activities", "UiPath.Core.Activities")]
[assembly: XmlnsDefinition("http://schemas.uipath.com/workflow/activities/uix", "UiPath.UIAutomationNext")]
[assembly: XmlnsDefinition("http://schemas.uipath.com/workflow/activities/uix", "UiPath.UIAutomationNext.Activities")]

namespace Reparo.UiPathBridge.Activities.Tests;

public class UiPathActivityAdaptersTests
{
    private const string Workflow = @"<Sequence xmlns='http://schemas.microsoft.com/netfx/2009/xaml/activities'
        xmlns:ss='clr-namespace:System.Security;assembly=System.Private.CoreLib'
        xmlns:ui='http://schemas.uipath.com/workflow/activities'
        xmlns:uix='http://schemas.uipath.com/workflow/activities/uix'
        xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <uix:NTypeInto Text='Over budget' ContinueOnError='True'>
    <uix:NTypeInto.Target><uix:TargetAnchorable FriendlyName=""'Reason'"" ScopeSelectorArgument=""&lt;wnd app='spendapp.exe' /&gt;"" FullSelectorArgument=""&lt;wnd aaname='Decision' /&gt;&lt;wnd ctrlname='Reason' /&gt;"" /></uix:NTypeInto.Target>
  </uix:NTypeInto>
  <uix:NTypeInto Text='[reason]' SecureText='{x:Null}'>
    <uix:NTypeInto.Target><uix:TargetAnchorable FullSelectorArgument='[selector]' Text='[OK]' /></uix:NTypeInto.Target>
  </uix:NTypeInto>
  <uix:NTypeInto SecureText='[password]'><uix:NTypeInto.Target><uix:TargetAnchorable FullSelectorArgument='[selector]' /></uix:NTypeInto.Target></uix:NTypeInto>
  <uix:NTypeInto Text='4321' IsPassword='True' />
  <uix:NTypeInto>
    <uix:NTypeInto.Text><InArgument x:TypeArguments='x:String'><Literal x:TypeArguments='x:String'>[draft]</Literal></InArgument></uix:NTypeInto.Text>
    <uix:NTypeInto.SecureText><InArgument x:TypeArguments='ss:SecureString' /></uix:NTypeInto.SecureText>
  </uix:NTypeInto>
  <uix:NClick ClickType='Double'><uix:NClick.Target><uix:TargetAnchorable FriendlyName='Approve' /></uix:NClick.Target></uix:NClick>
  <uix:NClick />
  <ui:Click ClickType='CLICK_DOUBLE'><ui:Click.Target><ui:Target Selector=""&lt;wnd aaname='Decision' /&gt;&lt;ctrl name='Approve &amp;amp; close' /&gt;"" /></ui:Click.Target></ui:Click>
  <ui:Click ContinueOnError='True'><ui:Click.Target><ui:Target Selector='[selector]' /></ui:Click.Target></ui:Click>
  <uix:NGetText TextString='[amount]'><uix:NGetText.Target><uix:TargetAnchorable FriendlyName='Amount' /></uix:NGetText.Target></uix:NGetText>
  <uix:NGetText><uix:NGetText.Target><uix:TargetAnchorable FriendlyName='Amount' /></uix:NGetText.Target></uix:NGetText>
  <ui:ExtractData DataTable='[requests]'><ui:ExtractData.Target><ui:Target Selector='[selector]' /></ui:ExtractData.Target></ui:ExtractData>
  <WriteLine Text='Over budget' />
</Sequence>";

    [Fact]
    public void BothAdaptersGiveTheSameAnswersForTheSameWorkflow()
    {
        var types = typeof(UiPathActivityAdaptersTests).Assembly;
        using var reader = new XamlXmlReader(new StringReader(Workflow), new XamlXmlReaderSettings { LocalAssembly = types });
        var live = ((Sequence)XamlServices.Load(reader)).Activities.Select(activity => new LiveUiPathActivity(activity, ImmutableDictionary<string, object>.Empty));
        var written = XElement.Parse(Workflow).Elements().Select(element => new XamlUiPathActivity(element));

        Assert.Equal(live.Select(AnswersFor), written.Select(AnswersFor));
    }

    private static object AnswersFor(IUiPathActivity activity) => new
    {
        Kind = UiPathActivities.KindOf(activity),
        Role = UiPathActivities.RoleOf(activity),
        ActionType = UiPathActivities.ActionTypeOf(activity),
        Input = UiPathActivities.InputOf(activity),
        Target = UiPathActivities.TargetOf(activity),
        Group = UiPathActivities.GroupOf(activity),
        Secure = UiPathActivities.TypesSecureText(activity),
        MayHaveFailed = UiPathActivities.MayHaveFailed(activity),
        NeverTellsItsFailure = UiPathActivities.NeverTellsItsFailure(activity),
    };
}
