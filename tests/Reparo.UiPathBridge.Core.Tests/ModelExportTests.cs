using System.Diagnostics;
using System.Xml.Linq;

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

    private static BlockDefinition DefinitionWith(string lastEventId, string lastEventName) =>
        new("Main-ReparoProcess_1", "Approve a spending request", Shape.Sequence, new[]
        {
            new[]
            {
                new BlockDefinition("Main-ReparoActivity_1", "Approve the request", Shape.Sequence, new[]
                {
                    new[]
                    {
                        new BlockDefinition("Main-ReparoEvent_1", "Count the attempt", Shape.Event, Array.Empty<IReadOnlyList<BlockDefinition>>()),
                        new BlockDefinition(lastEventId, lastEventName, Shape.Event, Array.Empty<IReadOnlyList<BlockDefinition>>()),
                    },
                }),
            },
        });

    private void Save(string text) => File.WriteAllText(SavedFile, text);

    private string ModelIn(ModelFormat format, BlockDefinition? definition = null) =>
        new ModelExport(format, new WorkflowFile(project, "Main.xaml"))
            .Of(definition ?? DefinitionWith("Main-ReparoEvent_2", "Confirm the approval"), (level, message) => logged.Add($"{level} {message}"));
}
