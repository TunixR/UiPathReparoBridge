using System.Activities;
using System.Activities.Validation;
using System.Xaml;
using System.Xml.Linq;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities.Tests;

public class RetrofittedValidationTests
{
    private const string Workflow = @"<Activity x:Class='Main' xmlns='http://schemas.microsoft.com/netfx/2009/xaml/activities'
        xmlns:s='clr-namespace:System;assembly=System.Private.CoreLib'
        xmlns:sap2010='http://schemas.microsoft.com/netfx/2010/xaml/activities/presentation'
        xmlns:ui='http://schemas.uipath.com/workflow/activities'
        xmlns:uix='http://schemas.uipath.com/workflow/activities/uix'
        xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Sequence sap2010:WorkflowViewState.IdRef='Sequence_1'>
    <Sequence.Variables>
      <Variable x:TypeArguments='x:String' Name='text' />
      <Variable x:TypeArguments='x:Int32' Name='pages' Default='3' />
    </Sequence.Variables>
    <WriteLine DisplayName='Start' Text='Start' sap2010:WorkflowViewState.IdRef='WriteLine_1' />
    <uix:NApplicationCard DisplayName='Use Spending' sap2010:WorkflowViewState.IdRef='NApplicationCard_1'>
      <uix:NApplicationCard.Body><ActivityAction x:TypeArguments='x:Object'>
        <Sequence DisplayName='Do' sap2010:WorkflowViewState.IdRef='Sequence_2'>
          <ui:Click DisplayName='Open' sap2010:WorkflowViewState.IdRef='Click_1'><ui:Click.Target><ui:Target /></ui:Click.Target></ui:Click>
          <ui:ForEach x:TypeArguments='x:String' Values='[text.Split(&quot;,&quot;c)]' DisplayName='Each request' sap2010:WorkflowViewState.IdRef='ForEach_1'>
            <ui:ForEach.Body><ActivityAction x:TypeArguments='x:String'>
              <ActivityAction.Argument><DelegateInArgument x:TypeArguments='x:String' Name='request' /></ActivityAction.Argument>
              <If DisplayName='Over budget?' Condition='[request = text]' sap2010:WorkflowViewState.IdRef='If_1'>
                <If.Then><uix:NClick DisplayName='Reject' sap2010:WorkflowViewState.IdRef='NClick_1'><uix:NClick.Target><uix:TargetAnchorable /></uix:NClick.Target></uix:NClick></If.Then>
                <If.Else><ui:Break sap2010:WorkflowViewState.IdRef='Break_1' /></If.Else>
              </If>
            </ActivityAction></ui:ForEach.Body>
          </ui:ForEach>
        </Sequence>
      </ActivityAction></uix:NApplicationCard.Body>
    </uix:NApplicationCard>
    <While DisplayName='Each page' Condition='[pages &gt; 0]' sap2010:WorkflowViewState.IdRef='While_1'>
      <Sequence sap2010:WorkflowViewState.IdRef='Sequence_4'>
      <TryCatch DisplayName='Try the page' sap2010:WorkflowViewState.IdRef='TryCatch_1'>
        <TryCatch.Try><uix:NClick DisplayName='Next' sap2010:WorkflowViewState.IdRef='NClick_2'><uix:NClick.Target><uix:TargetAnchorable /></uix:NClick.Target></uix:NClick></TryCatch.Try>
        <TryCatch.Catches><Catch x:TypeArguments='s:Exception' sap2010:WorkflowViewState.IdRef='Catch`1_1'><ActivityAction x:TypeArguments='s:Exception'>
          <Sequence DisplayName='Give up' sap2010:WorkflowViewState.IdRef='Sequence_3'>REBUILD_IN_CATCH<ui:Continue sap2010:WorkflowViewState.IdRef='Continue_1' /></Sequence>
        </ActivityAction></Catch></TryCatch.Catches>
      </TryCatch>REBUILD_IN_LOOP
      </Sequence>
    </While>
    <ui:InvokeWorkflowFile DisplayName='Sign out' WorkflowFileName='SignOut.xaml' sap2010:WorkflowViewState.IdRef='InvokeWorkflowFile_1' />REBUILD
  </Sequence>
</Activity>";

    private const string LeavesInABranch = @"<If DisplayName='Last page?' Condition='[pages = 1]' sap2010:WorkflowViewState.IdRef='If_9'><If.Then><ui:Break DisplayName='Leave' sap2010:WorkflowViewState.IdRef='Break_9' /></If.Then></If>";

    private const string JumpsInAnElseIf = @"<ui:IfElseIfV2 DisplayName='Which page?' sap2010:WorkflowViewState.IdRef='IfElseIfV2_9'><ui:IfElseIfV2.Then><ui:Continue DisplayName='Skip' sap2010:WorkflowViewState.IdRef='Continue_9' /></ui:IfElseIfV2.Then></ui:IfElseIfV2>";

    private const string WithoutABlock = @"
    <Parallel DisplayName='Notify' sap2010:WorkflowViewState.IdRef='Parallel_9'><WriteLine DisplayName='Finance' sap2010:WorkflowViewState.IdRef='WriteLine_9' /></Parallel>
    <uix:NCheckState DisplayName='Is it saved?' sap2010:WorkflowViewState.IdRef='NCheckState_9'>
      <uix:NCheckState.Target><uix:TargetAnchorable /></uix:NCheckState.Target>
      <uix:NCheckState.IfExists><WriteLine sap2010:WorkflowViewState.IdRef='WriteLine_10' /></uix:NCheckState.IfExists>
    </uix:NCheckState>
    <uix:NApplicationCard DisplayName='Use nothing' sap2010:WorkflowViewState.IdRef='NApplicationCard_9'>
      <uix:NApplicationCard.Body><ActivityAction x:TypeArguments='x:Object'><Sequence sap2010:WorkflowViewState.IdRef='Sequence_9' /></ActivityAction></uix:NApplicationCard.Body>
    </uix:NApplicationCard>";

    [Theory]
    [InlineData("", "", "")]
    [InlineData(LeavesInABranch, JumpsInAnElseIf, WithoutABlock, "RP-VAL-013: Leave", "RP-VAL-002: Which page?", "RP-VAL-013: Skip", "RP-VAL-002: Notify", "RP-VAL-002: Is it saved?", "RP-VAL-001: Use nothing")]
    public void StudioMarksWhatTheReportSaysToRebuildAndNothingElse(string inTheCatch, string inTheLoop, string atTheEnd, params string[] marked)
    {
        var (workflow, report) = Retrofit.Of(
            XElement.Parse(Workflow.Replace("REBUILD_IN_CATCH", inTheCatch, StringComparison.Ordinal).Replace("REBUILD_IN_LOOP", inTheLoop, StringComparison.Ordinal).Replace("REBUILD", atTheEnd, StringComparison.Ordinal)), "Main", _ => false);

        var errors = ActivityValidationServices.Validate(Loaded(workflow!)).Errors.Select(error => error.Message).ToList();

        Assert.Equal(marked.ToHashSet(), errors.Select(error => string.Concat(error.Split('\'')[..2])).ToHashSet());
        Assert.Equal(marked.Length, errors.Count);
        Assert.Equal(
            marked.Select(mark => mark.Split(": ")[1]).ToHashSet(),
            report.Where(line => line.Ask == RetrofitAsk.Rebuild).Select(line => line.Message.Split('\'')[1]).ToHashSet());
    }

    private static Activity Loaded(XElement workflow)
    {
        var process = workflow.Elements().Single(element => element.Name.LocalName == "ReparoProcess");
        process.Add(workflow.Attributes().Where(attribute => attribute.IsNamespaceDeclaration && process.Attribute(attribute.Name) is null));
        process.DescendantsAndSelf().Attributes("{http://schemas.microsoft.com/netfx/2010/xaml/activities/presentation}WorkflowViewState.IdRef").Remove();
        using var reader = new XamlXmlReader(new StringReader(process.ToString()), new XamlXmlReaderSettings { LocalAssembly = typeof(RetrofittedValidationTests).Assembly });
        return (Activity)XamlServices.Load(reader);
    }
}
