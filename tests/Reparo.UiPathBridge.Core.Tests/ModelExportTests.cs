using System.Diagnostics;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;

namespace Reparo.UiPathBridge.Core.Tests;

public sealed class ModelExportTests : IDisposable
{
    private const string Namespaces = @"xmlns='http://schemas.microsoft.com/netfx/2009/xaml/activities'
        xmlns:r='clr-namespace:Reparo.UiPathBridge.Activities;assembly=Reparo.UiPathBridge.Activities'
        xmlns:sap='http://schemas.microsoft.com/netfx/2009/xaml/activities/presentation'
        xmlns:sap2010='http://schemas.microsoft.com/netfx/2010/xaml/activities/presentation'
        xmlns:scg='clr-namespace:System.Collections.Generic;assembly=System.Private.CoreLib'
        xmlns:uix='http://schemas.uipath.com/workflow/activities/uix'
        xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";

    private const string SavedByStudio = @"<Activity x:Class='Main' " + Namespaces + @">
  <x:Members>
    <x:Property sap2010:Annotation.AnnotationText='The request to approve.' Name='request' Type='InArgument(x:String)' />
  </x:Members>
  <sap:VirtualizedContainerService.HintSize>818,454</sap:VirtualizedContainerService.HintSize>
  <sap2010:WorkflowViewState.IdRef>ActivityBuilder_1</sap2010:WorkflowViewState.IdRef>
  <TextExpression.NamespacesForImplementation>
    <scg:List x:TypeArguments='x:String' Capacity='1'><x:String>System</x:String></scg:List>
  </TextExpression.NamespacesForImplementation>
  <TextExpression.ReferencesForImplementation>
    <scg:List x:TypeArguments='AssemblyReference' Capacity='1'><AssemblyReference>System</AssemblyReference></scg:List>
  </TextExpression.ReferencesForImplementation>
  <r:ReparoProcess DisplayName='Approve a spending request' sap:VirtualizedContainerService.HintSize='500,900' sap2010:WorkflowViewState.IdRef='ReparoProcess_1'>
    <sap:WorkflowViewStateService.ViewState>
      <scg:Dictionary x:TypeArguments='x:String, x:Object'><x:Boolean x:Key='IsExpanded'>True</x:Boolean></scg:Dictionary>
    </sap:WorkflowViewStateService.ViewState>
    <r:ReparoActivity DisplayName='Approve the request' sap2010:WorkflowViewState.IdRef='ReparoActivity_1'>
      <r:ReparoEvent DisplayName='Count the attempt' sap2010:WorkflowViewState.IdRef='ReparoEvent_1'>
        <Assign sap:VirtualizedContainerService.HintSize='262,60' sap2010:WorkflowViewState.IdRef='Assign_1'>
          <Assign.Value><InArgument x:TypeArguments='x:Int32'>[attempts + 1]</InArgument></Assign.Value>
        </Assign>
      </r:ReparoEvent>
      <r:ReparoEvent DisplayName='Confirm the approval'>
        <uix:NClick DisplayName='Click Approve' sap2010:WorkflowViewState.IdRef='NClick_1'>
          <uix:NClick.Target>
            <uix:TargetAnchorable FullSelectorArgument='&lt;wnd ctrlname=&quot;Approve&quot; /&gt;' />
          </uix:NClick.Target>
        </uix:NClick>
        <sap2010:WorkflowViewState.IdRef>ReparoEvent_2</sap2010:WorkflowViewState.IdRef>
      </r:ReparoEvent>
    </r:ReparoActivity>
  </r:ReparoProcess>
</Activity>";

    private const string ReadByReparo = @"<Activity x:Class='Main' " + Namespaces + @">
  <x:Members>
    <x:Property sap2010:Annotation.AnnotationText='The request to approve.' Name='request' Type='InArgument(x:String)' />
  </x:Members>
  <sap2010:WorkflowViewState.IdRef>ActivityBuilder_1</sap2010:WorkflowViewState.IdRef>
  <r:ReparoProcess DisplayName='Approve a spending request' sap2010:WorkflowViewState.IdRef='Main-ReparoProcess_1'>
    <r:ReparoActivity DisplayName='Approve the request' sap2010:WorkflowViewState.IdRef='Main-ReparoActivity_1'>
      <r:ReparoEvent DisplayName='Count the attempt' sap2010:WorkflowViewState.IdRef='Main-ReparoEvent_1'>
        <Assign sap2010:WorkflowViewState.IdRef='Assign_1'>
          <Assign.Value><InArgument x:TypeArguments='x:Int32'>[attempts + 1]</InArgument></Assign.Value>
        </Assign>
      </r:ReparoEvent>
      <r:ReparoEvent DisplayName='Confirm the approval'>
        <uix:NClick DisplayName='Click Approve' sap2010:WorkflowViewState.IdRef='NClick_1'>
          <uix:NClick.Target>
            <uix:TargetAnchorable FullSelectorArgument='&lt;wnd ctrlname=&quot;Approve&quot; /&gt;' />
          </uix:NClick.Target>
        </uix:NClick>
        <sap2010:WorkflowViewState.IdRef>Main-ReparoEvent_2</sap2010:WorkflowViewState.IdRef>
      </r:ReparoEvent>
    </r:ReparoActivity>
  </r:ReparoProcess>
</Activity>";

    private readonly string project = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())).FullName;
    private readonly List<string> logged = new();

    private string SavedFile => Path.Combine(project, "Main.xaml");

    public void Dispose() => Directory.Delete(project, recursive: true);

    [Fact]
    public void TheXamlModelIsTheWorkflowFileWithFullBlockIdsAndWithoutWhatOnlyTheDesignerUses()
    {
        Save(SavedByStudio);

        var model = ModelIn(ModelFormat.Xaml);

        Assert.True(XNode.DeepEquals(XElement.Parse(ReadByReparo), XElement.Parse(model)), model);
        Assert.Empty(logged);
    }

    [Fact]
    public void TheCompactModelHasOneLinePerEvent()
    {
        Assert.Equal(
            "process Approve a spending request\n"
            + "  Main-ReparoEvent_1 \"Count the attempt\"\n"
            + "  Main-ReparoEvent_2 \"Confirm the \\\"aprobación\\\"\"",
            ModelIn(ModelFormat.Compact, DefinitionWith("Main-ReparoEvent_2", "Confirm the \"aprobación\"")));
    }

    [Fact]
    public void TheCompactModelOutlinesBranchesAndLoops()
    {
        Assert.Equal(
            "process Approve the spending requests\n"
            + "  Main-ReparoEvent_1 \"Open the list\"\n"
            + "  for Main-ReparoForEach_1: request in requests\n"
            + "    Main-ReparoEvent_2 \"Open the request\"\n"
            + "    for Main-ReparoForEach_2: line in lines\n"
            + "      Main-ReparoEvent_3 \"Check the line\"\n"
            + "    if Main-ReparoIf_1 \"Over budget?\"\n"
            + "      Main-ReparoEvent_4 \"Escalate\"\n"
            + "    else\n"
            + "      Main-ReparoEvent_5 \"Approve\"",
            ModelIn(ModelFormat.Compact, ReviewProcess.Definition));
    }

    [Fact]
    public void TheCompactModelOutlinesWhilesAndDoWhiles()
    {
        Assert.Equal(
            "process Work the queue\n"
            + "  while Main-ReparoWhile_1 \"Requests left?\"\n"
            + "    Main-ReparoEvent_1 \"Open the next request\"\n"
            + "    do Main-ReparoWhile_2 \"Not saved yet?\"\n"
            + "      Main-ReparoEvent_2 \"Save\"\n"
            + "    while\n"
            + "  Main-ReparoEvent_3 \"Close the queue\"",
            ModelIn(ModelFormat.Compact, Queue));
    }

    [Fact]
    public void TheCompactModelOutlinesSwitchesBreaksAndContinues()
    {
        Assert.Equal(
            "process Work the queue\n"
            + "  while Main-ReparoWhile_1 \"Requests left?\"\n"
            + "    Main-ReparoEvent_1 \"Open the next request\"\n"
            + "    if Main-ReparoIf_1 \"Already done?\"\n"
            + "      continue\n"
            + "    switch Main-ReparoSwitch_1 \"Request type?\"\n"
            + "    case Purchase\n"
            + "      Main-ReparoEvent_2 \"Approve\"\n"
            + "    if Main-ReparoIf_2 \"Last one?\"\n"
            + "      break\n"
            + "  do Main-ReparoWhile_2 \"Not saved yet?\"\n"
            + "    Main-ReparoEvent_3 \"Save\"\n"
            + "    if Main-ReparoIf_3 \"Saved?\"\n"
            + "      break\n"
            + "    else\n"
            + "      continue\n"
            + "  while\n"
            + "  Main-ReparoEvent_4 \"Close the queue\"",
            ModelIn(ModelFormat.Compact, Jumps));
    }

    [Fact]
    public void ReparoCountsInTheBpmnModelTheLoopsAroundEachEvent()
    {
        Assert.Equal(
            new Dictionary<string, int>
            {
                [ReviewProcess.OpenList] = 0,
                [ReviewProcess.OpenRequest] = 1,
                [ReviewProcess.CheckLine] = 2,
                [ReviewProcess.Escalate] = 1,
                [ReviewProcess.Approve] = 1,
            },
            ReparosLoops.AroundEachTask(ModelIn(ModelFormat.Bpmn, ReviewProcess.Definition)));
        Assert.Equal(
            new Dictionary<string, int> { ["Main-ReparoEvent_1"] = 1, ["Main-ReparoEvent_2"] = 2, ["Main-ReparoEvent_3"] = 0 },
            ReparosLoops.AroundEachTask(ModelIn(ModelFormat.Bpmn, Queue)));
        Assert.Equal(
            new Dictionary<string, int> { ["Main-ReparoEvent_1"] = 1, ["Main-ReparoEvent_2"] = 1, ["Main-ReparoEvent_3"] = 1, ["Main-ReparoEvent_4"] = 0 },
            ReparosLoops.AroundEachTask(ModelIn(ModelFormat.Bpmn, Jumps)));
    }

    [Fact]
    public void BreakFlowsOutOfItsLoopAndContinueToTheLoopsNextCheck()
    {
        Assert.Equal(
            new[]
            {
                "Main-ReparoEvent_1 --> Main-ReparoIf_1",
                "Main-ReparoEvent_2 --> Main-ReparoSwitch_1_join",
                "Main-ReparoEvent_3 --> Main-ReparoIf_3",
                "Main-ReparoEvent_4 --> process-end",
                "Main-ReparoIf_1 -Else-> Main-ReparoIf_1_join",
                "Main-ReparoIf_1 -Then: continue-> Main-ReparoWhile_1",
                "Main-ReparoIf_1_join --> Main-ReparoSwitch_1",
                "Main-ReparoIf_2 -Else-> Main-ReparoIf_2_join",
                "Main-ReparoIf_2 -Then: break-> Main-ReparoWhile_1_exit",
                "Main-ReparoIf_2_join --> Main-ReparoWhile_1",
                "Main-ReparoIf_3 -Else: continue-> Main-ReparoWhile_2_next",
                "Main-ReparoIf_3 -Then: break-> Main-ReparoWhile_2_exit",
                "Main-ReparoSwitch_1 -Case Purchase-> Main-ReparoEvent_2",
                "Main-ReparoSwitch_1 -otherwise-> Main-ReparoSwitch_1_join",
                "Main-ReparoSwitch_1_join --> Main-ReparoIf_2",
                "Main-ReparoWhile_1 --> Main-ReparoWhile_1_test",
                "Main-ReparoWhile_1_exit --> Main-ReparoWhile_2",
                "Main-ReparoWhile_1_test -done-> Main-ReparoWhile_1_exit",
                "Main-ReparoWhile_1_test -next pass-> Main-ReparoEvent_1",
                "Main-ReparoWhile_2 --> Main-ReparoEvent_3",
                "Main-ReparoWhile_2_exit --> Main-ReparoEvent_4",
                "Main-ReparoWhile_2_next -done-> Main-ReparoWhile_2_exit",
                "Main-ReparoWhile_2_next -next pass-> Main-ReparoWhile_2",
                "process-start --> Main-ReparoWhile_1",
            },
            FlowsIn(ModelIn(ModelFormat.Bpmn, Jumps)));
    }

    [Fact]
    public void InAForEachContinueFlowsToTheNextItemAndBreakOutOfTheLoop()
    {
        var model = ModelIn(
            ModelFormat.Bpmn,
            Blocks.Sequence(
                "Main-ReparoProcess_1",
                "Approve",
                Blocks.ForEach(
                    "Main-ReparoForEach_1",
                    "Each request",
                    "requests",
                    "request",
                    Blocks.Sequence(
                        "Main-ReparoActivity_1",
                        "Approve",
                        Blocks.Event("Main-ReparoEvent_1", "Open the request"),
                        Blocks.If("Main-ReparoIf_1", "Stop?", new[] { Blocks.Break("Main-ReparoBreak_1") }, new[] { Blocks.Continue("Main-ReparoContinue_1") })))));

        Assert.Equal(
            new[]
            {
                "Main-ReparoEvent_1 --> Main-ReparoIf_1",
                "Main-ReparoForEach_1 --> Main-ReparoEvent_1",
                "Main-ReparoForEach_1_exit --> process-end",
                "Main-ReparoForEach_1_next -all requests done-> Main-ReparoForEach_1_exit",
                "Main-ReparoForEach_1_next -next request-> Main-ReparoForEach_1",
                "Main-ReparoIf_1 -Else: continue-> Main-ReparoForEach_1_next",
                "Main-ReparoIf_1 -Then: break-> Main-ReparoForEach_1_exit",
                "process-start --> Main-ReparoForEach_1",
            },
            FlowsIn(model));
        Assert.Equal(new Dictionary<string, int> { ["Main-ReparoEvent_1"] = 1 }, ReparosLoops.AroundEachTask(model));
    }

    [Fact]
    public void ACaseThatHoldsNothingFlowsStraightToTheJoin()
    {
        var model = ModelIn(
            ModelFormat.Bpmn,
            Blocks.Sequence(
                "Main-ReparoProcess_1",
                "Route",
                Blocks.Sequence(
                    "Main-ReparoActivity_1",
                    "Route",
                    Blocks.Switch("Main-ReparoSwitch_1", "Request type?", ("Case Purchase", Array.Empty<BlockDefinition>()), ("Default", new[] { Blocks.Event("Main-ReparoEvent_1", "Archive") })))));

        Assert.Equal(
            new[]
            {
                "Main-ReparoEvent_1 --> Main-ReparoSwitch_1_join",
                "Main-ReparoSwitch_1 -Case Purchase-> Main-ReparoSwitch_1_join",
                "Main-ReparoSwitch_1 -Default-> Main-ReparoEvent_1",
                "Main-ReparoSwitch_1_join --> process-end",
                "process-start --> Main-ReparoSwitch_1",
            },
            FlowsIn(model));
    }

    [Fact]
    public void AWhileChecksBeforeEachPassAndADoWhileAfterIt()
    {
        var model = XElement.Parse(ModelIn(ModelFormat.Bpmn, Queue));

        var gateways = model.Descendants().Where(element => element.Name.LocalName == "exclusiveGateway")
            .Select(gateway => $"{(string)gateway.Attribute("id")!} '{(string?)gateway.Attribute("name")}'");
        var flows = model.Descendants().Where(element => element.Name.LocalName == "sequenceFlow")
            .Select(flow => $"{(string)flow.Attribute("sourceRef")!} -{(string?)flow.Attribute("name")}-> {(string)flow.Attribute("targetRef")!}");
        Assert.Equal(
            new[]
            {
                "Main-ReparoWhile_1 'Requests left?'",
                "Main-ReparoWhile_1_test ''",
                "Main-ReparoWhile_2 'Not saved yet?'",
                "Main-ReparoWhile_2_next ''",
            },
            gateways.OrderBy(gateway => gateway, StringComparer.Ordinal));
        Assert.Equal(
            new[]
            {
                "Main-ReparoEvent_1 --> Main-ReparoWhile_2",
                "Main-ReparoEvent_2 --> Main-ReparoWhile_2_next",
                "Main-ReparoEvent_3 --> process-end",
                "Main-ReparoWhile_1 --> Main-ReparoWhile_1_test",
                "Main-ReparoWhile_1_test -done-> Main-ReparoEvent_3",
                "Main-ReparoWhile_1_test -next pass-> Main-ReparoEvent_1",
                "Main-ReparoWhile_2 --> Main-ReparoEvent_2",
                "Main-ReparoWhile_2_next -done-> Main-ReparoWhile_1",
                "Main-ReparoWhile_2_next -next pass-> Main-ReparoWhile_2",
                "process-start --> Main-ReparoWhile_1",
            },
            flows.OrderBy(flow => flow, StringComparer.Ordinal));
    }

    public static TheoryData<string> Definitions => new() { "sequence", "branches and loops", "whiles", "switches, breaks and continues", "empty arms and loops", "no Events" };

    [Theory]
    [MemberData(nameof(Definitions))]
    public void TheBpmnModelIsValidBpmn(string definition)
    {
        var model = ModelIn(ModelFormat.Bpmn, definition switch
        {
            "sequence" => DefinitionWith("Main-ReparoEvent_2", "Confirm the approval"),
            "branches and loops" => ReviewProcess.Definition,
            "whiles" => Queue,
            "switches, breaks and continues" => Jumps,
            "empty arms and loops" => Blocks.Sequence(
                "Main-ReparoProcess_1",
                "Approve",
                Blocks.Sequence(
                    "Main-ReparoActivity_1",
                    "Approve",
                    Blocks.If("Main-ReparoIf_1", "Over budget?", Array.Empty<BlockDefinition>(), Array.Empty<BlockDefinition>()),
                    Blocks.ForEach("Main-ReparoForEach_1", "Each request", "requests", "request"),
                    Blocks.While("Main-ReparoWhile_1", "Requests left?"),
                    Blocks.DoWhile("Main-ReparoWhile_2", "Not saved yet?"))),
            _ => Blocks.Sequence("Main-ReparoProcess_1", "Approve"),
        });

        var schemas = new XmlSchemaSet { XmlResolver = new XmlUrlResolver() };
        schemas.Add(null, Path.Combine(AppContext.BaseDirectory, "bpmn20", "BPMN20.xsd"));
        var errors = new List<string>();
        XDocument.Parse(model).Validate(schemas, (_, error) => errors.Add(error.Message));

        Assert.Empty(errors);
    }

    [Fact]
    public void EachGatewaysDirectionComesFromItsFlows()
    {
        var model = XElement.Parse(ModelIn(ModelFormat.Bpmn, ReviewProcess.Definition));

        var directions = model.Descendants().Where(element => element.Name.LocalName == "exclusiveGateway")
            .ToDictionary(gateway => (string)gateway.Attribute("id")!, gateway => (string)gateway.Attribute("gatewayDirection")!);
        Assert.Equal(
            new Dictionary<string, string>
            {
                ["Main-ReparoForEach_1"] = "Converging",
                ["Main-ReparoForEach_1_next"] = "Diverging",
                ["Main-ReparoForEach_2"] = "Converging",
                ["Main-ReparoForEach_2_next"] = "Diverging",
                ["Main-ReparoIf_1"] = "Diverging",
                ["Main-ReparoIf_1_join"] = "Converging",
            },
            directions);
    }

    [Fact]
    public void AMissingWorkflowFileMakesTheModelBpmn()
    {
        Assert.Equal(ModelIn(ModelFormat.Bpmn), ModelIn(ModelFormat.Xaml));

        Assert.Equal($"Warning The Process model is bpmn, not xaml: {SavedFile} can't be read (FileNotFoundException)", Assert.Single(logged));
    }

    [Fact]
    public void AWorkflowFileThatIsNotXmlMakesTheModelBpmn()
    {
        Save("<Activity>");

        Assert.Equal(ModelIn(ModelFormat.Bpmn), ModelIn(ModelFormat.Xaml));

        Assert.Equal($"Warning The Process model is bpmn, not xaml: {SavedFile} can't be read (XmlException)", Assert.Single(logged));
    }

    [Fact]
    public void AnEventWithoutAnIdRefInTheWorkflowFileMakesTheModelBpmn()
    {
        Save(SavedByStudio);
        var definition = DefinitionWith("Main-1.7", "Confirm the approval");

        Assert.Equal(ModelIn(ModelFormat.Bpmn, definition), ModelIn(ModelFormat.Xaml, definition));

        Assert.Equal($"Warning The Process model is bpmn, not xaml: {SavedFile} has no IdRef for Event 'Confirm the approval'", Assert.Single(logged));
    }

    private static readonly BlockDefinition Queue = Blocks.Sequence(
        "Main-ReparoProcess_1",
        "Work the queue",
        Blocks.Sequence(
            "Main-ReparoActivity_1",
            "Work the queue",
            Blocks.While(
                "Main-ReparoWhile_1",
                "Requests left?",
                Blocks.Event("Main-ReparoEvent_1", "Open the next request"),
                Blocks.DoWhile("Main-ReparoWhile_2", "Not saved yet?", Blocks.Event("Main-ReparoEvent_2", "Save"))),
            Blocks.Event("Main-ReparoEvent_3", "Close the queue")));

    private static readonly BlockDefinition Jumps = Blocks.Sequence(
        "Main-ReparoProcess_1",
        "Work the queue",
        Blocks.Sequence(
            "Main-ReparoActivity_1",
            "Work the queue",
            Blocks.While(
                "Main-ReparoWhile_1",
                "Requests left?",
                Blocks.Event("Main-ReparoEvent_1", "Open the next request"),
                Blocks.If("Main-ReparoIf_1", "Already done?", new[] { Blocks.Continue("Main-ReparoContinue_1") }, Array.Empty<BlockDefinition>()),
                Blocks.Switch("Main-ReparoSwitch_1", "Request type?", ("Case Purchase", new[] { Blocks.Event("Main-ReparoEvent_2", "Approve") }), ("Default", Array.Empty<BlockDefinition>())),
                Blocks.If("Main-ReparoIf_2", "Last one?", new[] { Blocks.Break("Main-ReparoBreak_1") }, Array.Empty<BlockDefinition>())),
            Blocks.DoWhile(
                "Main-ReparoWhile_2",
                "Not saved yet?",
                Blocks.Event("Main-ReparoEvent_3", "Save"),
                Blocks.If("Main-ReparoIf_3", "Saved?", new[] { Blocks.Break("Main-ReparoBreak_2") }, new[] { Blocks.Continue("Main-ReparoContinue_2") })),
            Blocks.Event("Main-ReparoEvent_4", "Close the queue")));

    private static IEnumerable<string> FlowsIn(string model) =>
        XElement.Parse(model).Descendants().Where(element => element.Name.LocalName == "sequenceFlow")
            .Select(flow => $"{(string)flow.Attribute("sourceRef")!} -{(string?)flow.Attribute("name")}-> {(string)flow.Attribute("targetRef")!}")
            .OrderBy(flow => flow, StringComparer.Ordinal);

    private static BlockDefinition DefinitionWith(string lastEventId, string lastEventName) =>
        Blocks.Sequence(
            "Main-ReparoProcess_1",
            "Approve a spending request",
            Blocks.Sequence(
                "Main-ReparoActivity_1",
                "Approve the request",
                Blocks.Event("Main-ReparoEvent_1", "Count the attempt"),
                Blocks.Event(lastEventId, lastEventName)));

    private void Save(string text) => File.WriteAllText(SavedFile, text);

    private string ModelIn(ModelFormat format, BlockDefinition? definition = null) =>
        new ModelExport(format, new WorkflowFile(project, "Main.xaml"))
            .Of(definition ?? DefinitionWith("Main-ReparoEvent_2", "Confirm the approval"), (level, message) => logged.Add($"{level} {message}"));
}
