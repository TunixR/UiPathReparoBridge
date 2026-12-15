using System.Xml;
using System.Xml.Linq;

namespace Reparo.UiPathBridge.Core;

internal static class XamlModel
{
    private const string IdRef = "WorkflowViewState.IdRef";

    private static readonly HashSet<string> DesignerOnly = new()
    {
        "VirtualizedContainerService.HintSize",
        "WorkflowViewStateService.ViewState",
        "TextExpression.NamespacesForImplementation",
        "TextExpression.ReferencesForImplementation",
    };

    /// <summary>The workflow file without designer-only data and with full block ids, or null after one <paramref name="warn"/>.</summary>
    public static string? Of(BlockDefinition process, WorkflowFile file, Action<string> warn)
    {
        XElement workflow;
        try
        {
            using var text = File.OpenRead(file.FullPath);
            workflow = XElement.Load(text);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or XmlException)
        {
            warn($"{file.FullPath} can't be read ({exception.GetType().Name})");
            return null;
        }

        workflow.DescendantsAndSelf().Attributes().Where(attribute => DesignerOnly.Contains(attribute.Name.LocalName)).Remove();
        workflow.Descendants().Where(element => DesignerOnly.Contains(element.Name.LocalName)).Remove();
        var written = WriteBlockIds(workflow, process, file);
        var missing = process.Events.FirstOrDefault(block => !written.Contains(block.Id));
        if (missing is not null)
        {
            warn($"{file.FullPath} has no IdRef for Event '{missing.Name}'");
            return null;
        }

        return workflow.ToString();
    }

    // Reparo accepts a Continuation only to an Event id it finds in the model's text, and the file holds only its IdRef.
    private static HashSet<string> WriteBlockIds(XElement workflow, BlockDefinition process, WorkflowFile file)
    {
        var ids = process.Blocks.Prepend(process).Select(block => block.Id).ToHashSet();
        var written = new HashSet<string>();
        foreach (var attribute in workflow.DescendantsAndSelf().Attributes().Where(attribute => attribute.Name.LocalName == IdRef))
        {
            attribute.Value = IdFor(attribute.Value);
        }

        foreach (var element in workflow.Descendants().Where(element => element.Name.LocalName == IdRef))
        {
            element.Value = IdFor(element.Value);
        }

        return written;

        string IdFor(string idRef)
        {
            var id = file.IdOf(idRef);
            if (!ids.Contains(id))
            {
                return idRef;
            }

            written.Add(id);
            return id;
        }
    }
}
