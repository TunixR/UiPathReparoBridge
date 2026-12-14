using System.Xml;

namespace Reparo.UiPathBridge.Core;

public sealed class WorkflowFile
{
    private readonly string stem;

    public WorkflowFile(string projectDirectory, string path)
    {
        // UiPath gives the path as the Invoke Workflow File wrote it, which may be the full one.
        FullPath = Path.Combine(projectDirectory, path);
        var pathInProject = Path.GetRelativePath(projectDirectory, FullPath);
        stem = XmlConvert.EncodeLocalName(Path.ChangeExtension(pathInProject, null).Replace('\\', '/'))!;
    }

    internal string FullPath { get; }

    public string IdOf(string idRef) => $"{stem}-{idRef}";
}
