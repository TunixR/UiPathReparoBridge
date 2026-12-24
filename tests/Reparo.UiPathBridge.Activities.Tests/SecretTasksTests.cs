using System.Activities;
using System.Activities.Expressions;
using System.Activities.Statements;
using System.Net;
using System.Security;
using System.Text.Json;
using System.Xml.Linq;
using NSubstitute;
using Reparo.UiPathBridge.Core;
using UiPath.Core;
using UiPath.Core.Activities;
using UiPath.UIAutomationNext.Activities;
using UiPath.UIAutomationNext.Exceptions;

namespace Reparo.UiPathBridge.Activities.Tests;

public sealed class SecretTasksTests : IDisposable
{
    private const string Typed = "hunter2";
    private const string Fetched = "correct-horse";
    private const string Read = "ES91-2100";
    private const string Kept = "battery-staple";
    private static readonly string[] Secrets = { Typed, Fetched, Read, Kept };

    private readonly string project = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())).FullName;
    private readonly IRecoveryClient reparo = Substitute.For<IRecoveryClient>();
    private readonly List<string> logged = new();
    private string payload = "";

    public SecretTasksTests() =>
        reparo.RecoverAsync(Arg.Do<string>(sent => payload = sent), default!, default!, default, default).ReturnsForAnyArgs(new RecoveryEnd(RecoveryEnding.Failed));

    public void Dispose() => Directory.Delete(project, recursive: true);

    [Theory]
    [InlineData("xaml", "<Activity")]
    [InlineData("bpmn", "<definitions")]
    [InlineData("compact", "process Sign in")]
    public void ReparoNeverGetsASecretAndTheLogNeverHoldsOne(string format, string modelStart)
    {
        File.WriteAllText(Path.Combine(project, "Main.xaml"), SecretsInEveryPlace);
        var account = new Variable<string>();
        var read = new ReparoTask
        {
            DisplayName = "Read the account",
            Secret = true,
            Body = new Sequence { Variables = { account }, Activities = { new NGetText { Target = new() { FriendlyName = "'Account'" }, TextString = account, Reads = Read } } },
        };
        var typePlain = new ReparoTask { DisplayName = "Answer the question", Secret = true, Body = new NTypeInto { Target = new() { FriendlyName = "'Answer'" }, Text = Typed } };
        var typeSecure = new ReparoTask
        {
            DisplayName = "Enter the password",
            Body = new NTypeInto
            {
                Target = new() { FriendlyName = "'Password'" },
                SecureText = new LambdaValue<SecureString>(_ => Secure(Fetched)),
                Fails = StandIn.Of(
                    "UiPath.UIAutomationNext.Exceptions.VerifyActivityExecutionException < UiPath.UIAutomationNext.Exceptions.UiAutomationException",
                    new InvalidOperationException(),
                    $"Type activity verification failed. Expected text: \"{Fetched}\". Actual result: \"\"."),
            },
        };
        var activity = new ReparoActivity { DisplayName = "Sign in", Body = { read, typePlain, typeSecure } };
        var process = new ReparoProcess { DisplayName = "Sign in", Variables = { new Variable<SecureString>("password", _ => Secure(Kept)), new Variable<int>("attempts", 1) }, Body = { activity } };

        var thrown = Assert.ThrowsAny<Exception>(() => Run(process, format, (read, "ReparoTask_1"), (typePlain, "ReparoTask_2"), (typeSecure, "ReparoTask_3"), (activity, "ReparoActivity_1")));

        Assert.Equal("VerifyActivityExecutionException", thrown.GetType().Name);
        var sent = JsonDocument.Parse(payload).RootElement;
        Assert.StartsWith(modelStart, sent.GetProperty("model").GetString(), StringComparison.Ordinal);
        Assert.Equal(@"{""attempts"":1}", sent.GetProperty("variables").GetRawText());
        Assert.Equal(new (string?, string?, string?)[] { ("get_text", null, "***"), ("type_into", "***", "***") }, sent.GetProperty("ui_log").EnumerateArray().Select(entry => (Text(entry, "action_type"), Text(entry, "input"), Text(entry, "current_state"))));
        Assert.Equal("***", Text(sent.GetProperty("errored_act"), "input"));
        Assert.All(Secrets, secret => Assert.DoesNotContain(secret, payload + string.Join('\n', logged), StringComparison.Ordinal));
    }

    public static TheoryData<string, bool> Bodies => new()
    {
        { "types a password", true },
        { "types secure text in a Catch", true },
        { "types secure text in an activity from a library", true },
        { "types plain text", false },
    };

    [Theory]
    [MemberData(nameof(Bodies))]
    public void ATaskThatMayTypeSecureTextIsSecretWhicheverBranchRuns(string body, bool secret)
    {
        var plain = new NTypeInto { Target = new() { FriendlyName = "'Answer'" }, Text = Typed };
        var secure = new NTypeInto { SecureText = new LambdaValue<SecureString>(_ => Secure(Fetched)) };
        var types = new ReparoTask
        {
            Body = body switch
            {
                "types a password" => new NTypeInto { Target = new() { FriendlyName = "'Answer'" }, Text = Typed, IsPassword = true },
                "types secure text in a Catch" => new TryCatch { Try = plain, Catches = { new Catch<IOException> { Action = new() { Handler = secure } } } },
                "types secure text in an activity from a library" => new Sequence { Activities = { plain, new FromALibrary(secure) } },
                _ => plain,
            },
        };
        var failing = new ReparoTask { Body = new Do(() => throw new NodeNotFoundException()) };

        Assert.Throws<NodeNotFoundException>(() => Run(new ReparoProcess { Body = { new ReparoActivity { Body = { types, failing } } } }, "compact"));

        var entry = Assert.Single(JsonDocument.Parse(payload).RootElement.GetProperty("ui_log").EnumerateArray());
        Assert.Equal(secret ? "***" : Typed, Text(entry, "input"));
    }

    public static TheoryData<string, (string, object), bool> PasswordFields => new()
    {
        { "<wnd ctrlname='Pin' />", ("aastate", "focusable, protected"), true },
        { "<wnd ctrlname='Pin' />", ("aastate", "focusable, protected"), false },
        { "<webctrl id='password' tag='INPUT' />", ("type", "password"), true },
        { "<webctrl id='password' tag='INPUT' />", ("type", "password"), false },
    };

    [Theory]
    [MemberData(nameof(PasswordFields))]
    public void ATaskThatTypesPlainTextIntoAPasswordFieldIsSecret(string field, (string, object) says, bool modern)
    {
        const string Window = "<wnd app='spendapp.exe' title='Sign in' />";
        UiElement.Show(Window + field, ("aastate", "focusable"), ("text", ""), says);
        File.WriteAllText(Path.Combine(project, "Main.xaml"), TypesIntoAPasswordField);
        var types = new ReparoTask
        {
            Body = modern
                ? new NTypeInto { Target = new() { ScopeSelectorArgument = Window, FullSelectorArgument = field }, Text = Typed }
                : new SetValue { Target = new() { Selector = Window + field }, Text = Typed },
        };
        var fails = new ReparoTask { Body = new NTypeInto { Target = new() { ScopeSelectorArgument = Window, FullSelectorArgument = field }, Text = Typed, Fails = new NodeNotFoundException() } };

        Assert.Throws<NodeNotFoundException>(() => Run(new ReparoProcess { Body = { new ReparoActivity { Body = { types, fails } } } }, "xaml", (types, "ReparoTask_1"), (fails, "ReparoTask_2")));

        var sent = JsonDocument.Parse(payload).RootElement;
        var entry = Assert.Single(sent.GetProperty("ui_log").EnumerateArray());
        Assert.Equal(("***", "***", "***"), (Text(entry, "input"), Text(entry, "previous_state"), Text(entry, "current_state")));
        Assert.Equal("***", Text(sent.GetProperty("errored_act"), "input"));
        Assert.StartsWith("<Activity", sent.GetProperty("model").GetString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Typed, payload + string.Join('\n', logged), StringComparison.Ordinal);
    }

    public static TheoryData<bool> HandledOrNot => new() { false, true };

    [Theory]
    [MemberData(nameof(HandledOrNot))]
    public void ATaskIsSecretWhenItsPasswordFieldIsFoundOnlyAsTheTypingFails(bool handled)
    {
        const string Window = "<wnd app='spendapp.exe' title='Verify' />";
        const string Field = "<wnd ctrlname='Pin' />";
        UiElement.Show(Window + Field, ("aastate", "protected"), ("text", ""));
        File.WriteAllText(Path.Combine(project, "Main.xaml"), TypesIntoAPasswordField);
        var verified = new NTypeInto
        {
            Target = new() { ScopeSelectorArgument = Window, FullSelectorArgument = new LambdaValue<string>(_ => Field) },
            Text = Typed,
            Fails = StandIn.Of(
                "UiPath.UIAutomationNext.Exceptions.VerifyActivityExecutionException < UiPath.UIAutomationNext.Exceptions.UiAutomationException",
                new InvalidOperationException(),
                $"Type activity verification failed. Expected text: \"{Typed}\". Actual result: \"\"."),
        };
        var types = new ReparoTask { Body = handled ? new TryCatch { Try = verified, Catches = { new Catch<Exception>() } } : verified };
        var fails = new ReparoTask { Body = new Do(() => throw new NodeNotFoundException()) };

        Assert.ThrowsAny<Exception>(() => Run(new ReparoProcess { Body = { new ReparoActivity { Body = { types, fails } } } }, "xaml", (types, "ReparoTask_1"), (fails, "ReparoTask_2")));

        var sent = JsonDocument.Parse(payload).RootElement;
        Assert.Equal(handled ? null : "***", Text(sent.GetProperty("errored_act"), "input"));
        Assert.DoesNotContain(Typed, sent.GetProperty("errored_act").GetRawText() + BodyOf("ReparoTask_1", sent), StringComparison.Ordinal);
    }

    private static string BodyOf(string idRef, JsonElement sent) =>
        XElement.Parse(sent.GetProperty("model").GetString()!).Elements().Single(task => task.Attributes().Any(attribute => attribute.Value == $"Main-{idRef}")).ToString();

    private const string TypesIntoAPasswordField = $@"<Activity xmlns='http://schemas.microsoft.com/netfx/2009/xaml/activities'
        xmlns:r='clr-namespace:Reparo.UiPathBridge.Activities;assembly=Reparo.UiPathBridge.Activities'
        xmlns:sap2010='http://schemas.microsoft.com/netfx/2010/xaml/activities/presentation'
        xmlns:uix='http://schemas.uipath.com/workflow/activities/uix'>
  <r:ReparoTask sap2010:WorkflowViewState.IdRef='ReparoTask_1'><uix:NTypeInto Text='{Typed}' /></r:ReparoTask>
  <r:ReparoTask sap2010:WorkflowViewState.IdRef='ReparoTask_2'><uix:NTypeInto Text='{Typed}' /></r:ReparoTask>
</Activity>";

    private const string SecretsInEveryPlace = $@"<Activity xmlns='http://schemas.microsoft.com/netfx/2009/xaml/activities'
        xmlns:r='clr-namespace:Reparo.UiPathBridge.Activities;assembly=Reparo.UiPathBridge.Activities'
        xmlns:sap2010='http://schemas.microsoft.com/netfx/2010/xaml/activities/presentation'
        xmlns:ss='clr-namespace:System.Security;assembly=System.Private.CoreLib'
        xmlns:uix='http://schemas.uipath.com/workflow/activities/uix'
        xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <r:ReparoProcess DisplayName='Sign in'>
    <r:ReparoProcess.Variables>
      <Variable x:TypeArguments='ss:SecureString' Default='[New System.Net.NetworkCredential(&quot;&quot;, &quot;{Kept}&quot;).SecurePassword]' Name='password' />
    </r:ReparoProcess.Variables>
    <r:ReparoActivity DisplayName='Sign in' sap2010:WorkflowViewState.IdRef='ReparoActivity_1'>
      <r:ReparoTask DisplayName='Read the account' Secret='True' sap2010:WorkflowViewState.IdRef='ReparoTask_1'>
        <If Condition='[account = &quot;{Read}&quot;]' />
      </r:ReparoTask>
      <r:ReparoTask DisplayName='Answer the question' Secret='True' sap2010:WorkflowViewState.IdRef='ReparoTask_2'>
        <uix:NTypeInto Text='{Typed}'><uix:NTypeInto.VerifyOptions><uix:VerifyExecutionTypeIntoOptions ExpectedText='{Typed}' /></uix:NTypeInto.VerifyOptions></uix:NTypeInto>
      </r:ReparoTask>
      <r:ReparoTask DisplayName='Enter the password' sap2010:WorkflowViewState.IdRef='ReparoTask_3'>
        <uix:NTypeInto SecureText='[New System.Net.NetworkCredential(&quot;&quot;, &quot;{Fetched}&quot;).SecurePassword]' />
      </r:ReparoTask>
    </r:ReparoActivity>
  </r:ReparoProcess>
</Activity>";

    private sealed class FromALibrary : NativeActivity
    {
        private readonly Activity body;

        public FromALibrary(Activity body) => this.body = body;

        protected override void CacheMetadata(NativeActivityMetadata metadata) => metadata.AddImplementationChild(body);

        protected override void Execute(NativeActivityContext context) => context.ScheduleActivity(body);
    }

    private static SecureString Secure(string text) => new NetworkCredential(string.Empty, text).SecurePassword;

    private static string? Text(JsonElement owner, string name) => owner.GetProperty(name).GetString();

    private void Run(ReparoProcess process, string format, params (object Block, string IdRef)[] idRefs)
    {
        var settings = new ProjectSettings(reparo)
        {
            Variables = { ["REPARO_ROBOT_KEY"] = "robot-key", ["REPARO_MODEL_FORMAT"] = format },
            Tab = { ["Reparo.Connection.BaseUrl"] = "https://reparo.example/" },
        };
        CompiledWorkflow.Run(process, idRefs: idRefs.ToDictionary(block => block.Block, block => block.IdRef), logged: logged, project: project, settings: settings);
    }
}
