namespace Reparo.UiPathBridge.Core.Tests;

public class UiPathActivitiesTests
{
    private const string Form = "<wnd app='spendapp.exe' title='Spending requests' /><wnd aaname='Decision' /><wnd ctrlname='Reason' />";

    public static TheoryData<string, bool, bool, UiPathActivityKind> Kinds => new()
    {
        { "Assign", false, false, UiPathActivityKind.NotUi },
        { "InvokeWorkflowFile", false, true, UiPathActivityKind.NotUi },
        { "NClick", true, false, UiPathActivityKind.Action },
        { "NGetText", true, true, UiPathActivityKind.Read },
        { "ExtractData", true, true, UiPathActivityKind.Read },
        { "NCheckState", true, true, UiPathActivityKind.Check },
        { "NCheckElement", true, false, UiPathActivityKind.Check },
        { "UiElementExists", true, true, UiPathActivityKind.Check },
        { "WaitUiElementAppear", true, true, UiPathActivityKind.Check },
        { "WaitUiElementVanish", true, false, UiPathActivityKind.Check },
        { "TextExists", true, true, UiPathActivityKind.Check },
    };

    [Theory]
    [MemberData(nameof(Kinds))]
    public void AUiPathActivityWithAUiTargetIsACheckByItsTypeElseAReadWhenItGivesSomethingBack(string type, bool hasTarget, bool hasOutput, UiPathActivityKind kind) =>
        Assert.Equal(kind, UiPathActivities.KindOf(new FakeUiPathActivity(type, hasTarget ? new ModernTarget(null, null, null) : null, hasOutput)));

    [Theory]
    [InlineData("CommentOut", UiPathActivityRole.Comment)]
    [InlineData("Continue", UiPathActivityRole.Jump)]
    [InlineData("InvokeWorkflowFile", UiPathActivityRole.Invoke)]
    [InlineData("OpenBrowser", UiPathActivityRole.Card)]
    [InlineData("Pick", UiPathActivityRole.ControlFlow)]
    [InlineData("InterruptibleWhile", UiPathActivityRole.Loop)]
    [InlineData("ForEachRow", UiPathActivityRole.Loop)]
    [InlineData("NForEachUiElement", UiPathActivityRole.Loop)]
    [InlineData("RetryScope", UiPathActivityRole.Wrapper)]
    [InlineData("NClick", UiPathActivityRole.Step)]
    public void AUiPathActivityHasTheRoleOfItsType(string type, UiPathActivityRole role) =>
        Assert.Equal(role, UiPathActivities.RoleOf(new FakeUiPathActivity(type)));

    [Theory]
    [InlineData("NTypeInto", "type_into")]
    [InlineData("NClick", "click")]
    [InlineData("NGoToUrl", "go_to_url")]
    [InlineData("NSAPCallTransaction", "sap_call_transaction")]
    [InlineData("NCheckState", "check_state")]
    [InlineData("UiElementExists", "ui_element_exists")]
    [InlineData("TypeSecureText", "type_secure_text")]
    [InlineData("Navigate", "navigate")]
    [InlineData("OCRText", "ocr_text")]
    public void TheActionTypeIsTheTypeNameInSnakeCaseWithoutTheModernN(string type, string actionType) =>
        Assert.Equal(actionType, UiPathActivities.ActionTypeOf(new FakeUiPathActivity(type)));

    public static TheoryData<string, string?> Inputs => new()
    {
        { "Text=Over budget", "Over budget" },
        { "Text=Over budget;ClickType=Double", "Over budget" },
        { "Shortcuts=[d(hk)][k(enter)][u(hk)]", "[d(hk)][k(enter)][u(hk)]" },
        { "Key=Enter", "enter" },
        { "Key=a;KeyModifiers=Ctrl, Shift", "ctrl+shift+a" },
        { "Key=F5;KeyModifiers=None", "f5" },
        { "Item=Approved", "Approved" },
        { "Items=Approved, Urgent", "Approved, Urgent" },
        { "MultipleItems=Approved, Urgent", "Approved, Urgent" },
        { "Url=https://spend.example/requests", "https://spend.example/requests" },
        { "SingleFilePath=C:\\in\\a.pdf", "C:\\in\\a.pdf" },
        { "MultiFilePaths=a.pdf, b.pdf", "a.pdf, b.pdf" },
        { "Action=Uncheck", "Uncheck" },
        { "Direction=Down;MovementUnits=5", "Down 5" },
        { "Direction=Down", "Down" },
        { "ClickType=Double;MouseButton=Left", "Double" },
        { "ClickType=Single;MouseButton=Right", "Right" },
        { "ClickType=CLICK_DOUBLE;MouseButton=BTN_RIGHT", "CLICK_DOUBLE BTN_RIGHT" },
        { "ClickType=Single;MouseButton=Left", null },
        { "ClickType=CLICK_SINGLE;MouseButton=BTN_LEFT", null },
        { "Text=;Url=https://spend.example", "https://spend.example" },
        { "Text=Over budget;IsPassword=False", "Over budget" },
        { "Text=hunter2;IsPassword=True", "***" },
        { "SecureText=", "***" },
        { "Attribute=aaname", null },
        { "", null },
    };

    [Theory]
    [MemberData(nameof(Inputs))]
    public void AnActionsInputIsItsFirstInputPropertyThatIsSet(string properties, string? input) =>
        Assert.Equal(input, UiPathActivities.InputOf(FakeUiPathActivity.Modern("NClick") with { Properties = PropertiesOf(properties) }));

    [Theory]
    [InlineData("NTypeInto", "SecureText=", true)]
    [InlineData("NTypeInto", "Text=hunter2;IsPassword=True", true)]
    [InlineData("TypeSecureText", "", true)]
    [InlineData("NSAPLogin", "Username=ana;SecurePassword=", true)]
    [InlineData("NTypeInto", "Text=Over budget;IsPassword=False", false)]
    [InlineData("NClick", "", false)]
    public void AUiPathActivityTypesSecureTextWhenItTakesASecureStringOrSaysItsTextIsAPassword(string type, string properties, bool typesIt) =>
        Assert.Equal(typesIt, UiPathActivities.TypesSecureText(FakeUiPathActivity.Modern(type) with { Properties = PropertiesOf(properties) }));

    [Theory]
    [InlineData("Attribute=aaname", "aaname")]
    [InlineData("Text=42 EUR", null)]
    public void AReadsInputIsOnlyTheAttributeItAsksFor(string properties, string? input) =>
        Assert.Equal(input, UiPathActivities.InputOf(FakeUiPathActivity.Modern("NGetAttribute", hasOutput: true) with { Properties = PropertiesOf(properties) }));

    public static TheoryData<UiTarget?, string?> Targets => new()
    {
        { null, null },
        { new ModernTarget("'Reason'", "Reason:", Form), "'Reason'" },
        { new ModernTarget(null, "Reason:", Form), "Reason:" },
        { new ModernTarget(" ", "", Form), Form },
        { new ModernTarget(null, null, null), null },
        { new ModernTarget(new string('r', 201), null, null), new string('r', 200) },
        { new ClassicTarget("<wnd app='spendapp.exe' /><ctrl name='Approve &amp; close' role='push button' />"), "Approve & close" },
        { new ClassicTarget("<html app='chrome.exe' /><webctrl aaname='Approve' name='btn-7' />"), "Approve" },
        { new ClassicTarget(Form), Form },
        { new ClassicTarget("\"<ctrl name='\" + requester + \"' />\""), "\"<ctrl name='\" + requester + \"' />\"" },
        { new ClassicTarget(null), null },
    };

    [Theory]
    [MemberData(nameof(Targets))]
    public void TheTargetIsTheNameAnAuthorWouldKnowTheElementByElseItsSelector(UiTarget? target, string? expected) =>
        Assert.Equal(expected, UiPathActivities.TargetOf(new FakeUiPathActivity("NClick", target)));

    [Theory]
    [InlineData(Form, "Decision")]
    [InlineData("<wnd aaname='Decision' /><wnd ctrlname='Reason' />", "Decision")]
    [InlineData("<wnd title='Spending requests' /><wnd aaname='Decision' /><wnd name='Notes' /><wnd cls='Edit' /><wnd ctrlname='Reason' />", "Notes")]
    [InlineData("<wnd app='spendapp.exe' title='Spending requests' /><wnd ctrlname='Reason' />", "root")]
    [InlineData("<wnd app='spendapp.exe' title='Spending requests' />", "root")]
    [InlineData("<wnd ctrlname='Reason' />", "root")]
    [InlineData("<html app='chrome.exe' /><webctrl title='Line &quot;A&quot;' /><webctrl aaname='Approve' />", "Line \"A\"")]
    [InlineData("\"<wnd aaname='Decision' /><ctrl name='\" + requester + \"' />\"", "root")]
    [InlineData("", "root")]
    [InlineData(null, "root")]
    public void TheGroupIsTheNearestNamedNodeAboveTheElementAndBelowTheTopLevelWindow(string? selector, string group)
    {
        Assert.Equal(group, UiPathActivities.GroupOf(FakeUiPathActivity.Modern("NClick", selector: selector)));
        Assert.Equal(group, UiPathActivities.GroupOf(FakeUiPathActivity.Classic("Click", selector)));
    }

    private static Dictionary<string, string> PropertiesOf(string properties) =>
        properties.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(pair => pair.Split('=', 2)).ToDictionary(pair => pair[0], pair => pair[1]);
}
