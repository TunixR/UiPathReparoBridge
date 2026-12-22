using System.Xml;
using System.Xml.Linq;

namespace Reparo.UiPathBridge.Core;

internal static class XamlModel
{
    private static readonly HashSet<string> DesignerOnly = new()
    {
        "VirtualizedContainerService.HintSize",
        "WorkflowViewStateService.ViewState",
        "TextExpression.NamespacesForImplementation",
        "TextExpression.ReferencesForImplementation",
    };

    /// <summary>The workflow file without designer-only data and secrets, and with full block ids, or null after one <paramref name="warn"/>.</summary>
    public static string? Of(BlockDefinition process, WorkflowFile file, IEnumerable<string> sentVariables, Action<string> warn)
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
        workflow.DescendantNodes().Where(node => node is XComment or XProcessingInstruction).Remove();
        var written = WriteBlockIds(workflow, process, file);
        var missing = process.Tasks.FirstOrDefault(block => !written.Contains(block.Id));
        if (missing is not null)
        {
            warn($"{file.FullPath} has no IdRef for Task '{missing.Name}'");
            return null;
        }

        MaskSecrets(workflow, process, sentVariables.ToHashSet());
        return workflow.ToString();
    }

    private static void MaskSecrets(XElement workflow, BlockDefinition process, HashSet<string> sentVariables)
    {
        var tasks = process.Tasks.ToDictionary(block => block.Id);
        var bodies = workflow.Descendants().Where(IsSecret).Elements();
        var neverSent = workflow.Descendants().Where(element => element.Name.LocalName == "ReparoProcess.Variables").Elements()
            .Where(variable => !sentVariables.Contains((string?)variable.Attribute("Name") ?? ""));
        foreach (var element in bodies.Concat(neverSent).ToList())
        {
            XamlMask.Values(element);
        }

        // A Task the definition misses, such as one in a UiPath Switch, may be secret without anyone knowing.
        bool IsSecret(XElement element) =>
            tasks.TryGetValue(IdRefOf(element) ?? "", out var known) ? known.Secret : element.Name.LocalName is "ReparoTask" or "ReparoSubprocess";
    }

    private static string? IdRefOf(XElement element) =>
        element.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName == XamlMask.IdRef)?.Value
        ?? element.Elements().FirstOrDefault(property => property.Name.LocalName == XamlMask.IdRef)?.Value;

    // Reparo accepts a Continuation only to a Task id it finds in the model's text, and the file holds only its IdRef.
    private static HashSet<string> WriteBlockIds(XElement workflow, BlockDefinition process, WorkflowFile file)
    {
        var ids = process.Blocks.Prepend(process).Select(block => block.Id).ToHashSet();
        var written = new HashSet<string>();
        foreach (var attribute in workflow.DescendantsAndSelf().Attributes().Where(attribute => attribute.Name.LocalName == XamlMask.IdRef))
        {
            attribute.Value = IdFor(attribute.Value);
        }

        foreach (var element in workflow.Descendants().Where(element => element.Name.LocalName == XamlMask.IdRef))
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
