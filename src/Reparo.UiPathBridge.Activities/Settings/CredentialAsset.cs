using System.Activities;
using System.Security;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

/// <summary>
/// UiPath's Get Credential, run as a hidden child so that the Robot key is in no argument, property or UiPath variable
/// that tracing logs.
/// </summary>
internal sealed class CredentialAsset
{
    // From UiPath.System.Activities, which every Process project has and the Bridge doesn't reference.
    private const string GetCredential = "UiPath.Core.Activities.GetRobotCredential";

    private readonly Variable<string?> name = new();
    private readonly Variable<string?> folder = new();
    private readonly Variable<SecureString?> password = new();
    private Activity? getCredential;

    public bool CanRead => getCredential is not null;

    public void Declare(NativeActivityMetadata metadata)
    {
        getCredential ??= Create();
        metadata.AddImplementationVariable(name);
        metadata.AddImplementationVariable(folder);
        metadata.AddImplementationVariable(password);
        if (getCredential is not null)
        {
            metadata.AddImplementationChild(getCredential);
        }
    }

    public void Read(NativeActivityContext context, RobotKeyAsset asset, CompletionCallback read, FaultCallback unreadable)
    {
        name.Set(context, asset.Name);
        folder.Set(context, asset.Folder);
        context.ScheduleActivity(getCredential, read, unreadable);
    }

    public SecureString? Password(NativeActivityContext context) => password.Get(context);

    private Activity? Create()
    {
        var type = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(GetCredential)).FirstOrDefault(found => found is not null)
            ?? Type.GetType($"{GetCredential}, UiPath.System.Activities");
        if (type is null)
        {
            return null;
        }

        var activity = (Activity)Activator.CreateInstance(type)!;
        activity.DisplayName = "Reparo: read the Robot key";
        type.GetProperty("AssetName")!.SetValue(activity, new InArgument<string?>(name));
        type.GetProperty("FolderPath")!.SetValue(activity, new InArgument<string?>(folder));
        type.GetProperty("Password")!.SetValue(activity, new OutArgument<SecureString?>(password));
        return activity;
    }
}
