using System.Xml;

namespace Reparo.UiPathBridge.Core;

public sealed class WorkflowFile
{
    private readonly string stem;

    public WorkflowFile(string projectDirectory, string path)
    {
        // UiPath gives the path as the Invoke Workflow File wrote it, which may be the full one.
        var pathInProject = Path.GetRelativePath(projectDirectory, Path.Combine(projectDirectory, path));
        stem = XmlConvert.EncodeLocalName(Path.ChangeExtension(pathInProject, null).Replace('\\', '/'))!;
    }

    public string IdOf(string idRef) => $"{stem}-{idRef}";
}
