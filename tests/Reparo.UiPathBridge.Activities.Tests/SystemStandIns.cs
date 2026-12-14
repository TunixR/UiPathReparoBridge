using System.Activities;
using System.Net;
using System.Security;

// UiPath's Get Credential, from UiPath.System.Activities, with the members the Bridge sets by name. It reads the
// Credential assets from the stand-ins' own Orchestrator extension.
namespace UiPath.Core.Activities
{
    // Asynchronous like UiPath's own, which reads the asset from Orchestrator.
    internal sealed class GetRobotCredential : AsyncCodeActivity
    {
        public InArgument<string> AssetName { get; set; } = new();

        public InArgument<string> FolderPath { get; set; } = new();

        public OutArgument<string> Username { get; set; } = new();

        public OutArgument<SecureString> Password { get; set; } = new();

        protected override IAsyncResult BeginExecute(AsyncCodeActivityContext context, AsyncCallback callback, object state)
        {
            var assets = context.GetExtension<Reparo.UiPathBridge.Activities.Tests.Orchestrator>();
            var (name, folder) = (AssetName.Get(context), FolderPath.Get(context));
            var read = Task.Run(() => assets.Read(name, folder));
            var result = new TaskCompletionSource<string>(state);
            read.ContinueWith(_ =>
            {
                if (read.IsFaulted)
                {
                    result.SetException(read.Exception!.InnerException!);
                }
                else
                {
                    result.SetResult(read.Result);
                }

                callback(result.Task);
            });
            return result.Task;
        }

        protected override void EndExecute(AsyncCodeActivityContext context, IAsyncResult result)
        {
            var password = ((Task<string>)result).GetAwaiter().GetResult();
            Username.Set(context, "robot");
            Password.Set(context, new NetworkCredential(string.Empty, password).SecurePassword);
        }
    }
}

namespace Reparo.UiPathBridge.Activities.Tests
{
    internal sealed class Orchestrator
    {
        private readonly Dictionary<(string Name, string? Folder), string> assets = new();

        public void Holds(string name, string? folder, string password) => assets[(name, folder)] = password;

        // UiPath's own fails with an OrchestratorHttpException, such as a 404 for a missing asset.
        public string Read(string name, string? folder) =>
            assets.TryGetValue((name, folder), out var password) ? password : throw new InvalidOperationException("404");
    }
}
