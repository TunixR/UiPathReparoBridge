using System.Activities;
using System.Reflection;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

internal sealed class BlockIds
{
    private readonly WorkflowFile file;
    private readonly Dictionary<object, string> idRefs;

    public BlockIds(Activity root, WorkflowFile file)
    {
        this.file = file;
        // Studio compiles each workflow file to a class, and the IdRefs survive only in this internal property of it.
        // A later Studio may drop it, and the run must still start.
        idRefs = root.GetType().GetProperty("IdRefDictionary", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.GetValue(root) as Dictionary<object, string> ?? new();
    }

    // A file written by hand or by an agent may leave an IdRef out, and Studio still runs it.
    public string Of(ReparoBlock block) => file.IdOf(idRefs.GetValueOrDefault(block, block.Id));

    public string StemOf(string invokedFile) => file.StemOf(invokedFile);
}
