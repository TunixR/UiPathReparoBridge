using Reparo.UiPathBridge.Core;

internal sealed class ProbeClick : IUiPathActivity
{
    public string TypeName => "NClick";

    public UiTarget Target => new ModernTarget("'Request 104'", Text: null, "<wnd app='spendapp.exe' title='Spending requests' /><wnd aaname='Pending' /><wnd ctrlname='Request104' />");

    public bool HasOutput => false;

    public bool? FoundItsElement => true;

    public string? TextOf(string name) => null;

    public bool IsSet(string name) => false;
}
