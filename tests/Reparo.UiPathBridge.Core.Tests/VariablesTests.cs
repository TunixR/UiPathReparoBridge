using System.Data;
using System.Net;
using System.Net.Mail;
using System.Security;
using System.Text.Encodings.Web;
using System.Text.Json;
using Newtonsoft.Json.Linq;

namespace Reparo.UiPathBridge.Core.Tests;

public class VariablesTests
{
    private const string Failed = "Main-ReparoEvent_1";

    private static readonly ModelExport Model = new(ModelFormat.Bpmn, new WorkflowFile(@"C:\project", "Main.xaml"));

    private static readonly BlockDefinition Process = new("Main-ReparoProcess_1", "Approve a spending request", Shape.Sequence, new[]
    {
        new[]
        {
            new BlockDefinition("Main-ReparoActivity_1", "Approve the request", Shape.Sequence, new[]
            {
                new[] { new BlockDefinition(Failed, "Confirm the approval", Shape.Event, Array.Empty<IReadOnlyList<BlockDefinition>>()) },
            }),
        },
    });

    private static readonly Failure ElementMissing = new(FailureKind.UiFailure, new(ErrorCode.UiElementTimeout, "The UI element this Event acts on was not found (NodeNotFoundException)."));

    private static readonly JsonSerializerOptions Unescaped = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly ScriptedReparo reparo = new();
    private readonly List<string> logged = new();

    public VariablesTests() => reparo.Answer = Recovered("{}");

    private JsonElement Sent => JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement.GetProperty("variables");

    public static TheoryData<Type, object?> KeptLive => new()
    {
        { typeof(SecureString), new SecureString() },
        { typeof(SecureString), null },
        { typeof(NetworkCredential), new NetworkCredential("ana", "p4ss") },
        { typeof(object), "400" },
        { typeof(Counter), Counter.At(42) },
        { typeof(Exception), new InvalidOperationException("boom") },
        { typeof(DataRow), Requests().Rows[0] },
        { typeof(MailMessage), new MailMessage("ana@example.com", "luis@example.com") },
        { typeof(System.Diagnostics.Process), System.Diagnostics.Process.GetCurrentProcess() },
        { typeof(string), "\ud800" },
        { typeof(DataTable), new DataTable { Columns = { { "password", typeof(SecureString) } } } },
        { typeof(Batch), new Batch { Id = 7 } },
        { typeof(Dictionary<string, Approval>), new Dictionary<string, Approval> { ["ana"] = Approval.By("ana") } },
        { typeof(Stream), new MemoryStream() },
        { typeof(Dictionary<string, object>), new Dictionary<string, object> { ["amount"] = 400 } },
        { typeof(Dictionary<string, object>), new Dictionary<string, object> { ["password"] = new SecureString() } },
        { typeof(Dictionary<string, int>), new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["Amount"] = 400 } },
    };

    [Theory]
    [MemberData(nameof(KeptLive))]
    public async Task AVariableKeptLiveComesBackAsTheSameObjectAndIsNeverSent(Type type, object? value)
    {
        Assert.Same(value, await ThroughARecoveryAsync(type, value));
        Assert.Empty(Sent.EnumerateObject());
    }

    public static TheoryData<Type, object?, string> Carried => new()
    {
        { typeof(string), "Compra de añadidos \"urgente\"", @"""Compra de añadidos \""urgente\""""" },
        { typeof(string), null, "null" },
        { typeof(string), "2026-12-10T08:30:15Z", @"""2026-12-10T08:30:15Z""" },
        { typeof(bool), true, "true" },
        { typeof(char), 'x', @"""x""" },
        { typeof(int), 400, "400" },
        { typeof(int?), null, "null" },
        { typeof(long), 9223372036854775807, "9223372036854775807" },
        { typeof(double), 0.1 + 0.2, "0.30000000000000004" },
        { typeof(double), double.NaN, @"""NaN""" },
        { typeof(decimal), 12345678901234567890.123456789m, "12345678901234567890.123456789" },
        { typeof(Guid), Guid.Parse("ab144b93-396e-4377-a6ed-1453c2531da8"), @"""ab144b93-396e-4377-a6ed-1453c2531da8""" },
        { typeof(DayOfWeek), DayOfWeek.Monday, "1" },
        { typeof(Uri), new Uri("https://example.com/a?b=1"), @"""https://example.com/a?b=1""" },
        { typeof(DateTime), new DateTime(2026, 12, 10, 8, 30, 15), @"""2026-12-10T08:30:15""" },
        { typeof(DateTime), new DateTime(2026, 12, 10, 8, 30, 15, DateTimeKind.Utc), @"""2026-12-10T08:30:15Z""" },
        { typeof(DateTimeOffset), new DateTimeOffset(2026, 12, 10, 8, 30, 15, TimeSpan.FromHours(5)), @"""2026-12-10T08:30:15+05:00""" },
        { typeof(TimeSpan), new TimeSpan(1, 30, 30), @"""01:30:30""" },
        { typeof(byte[]), new byte[] { 1, 2, 255 }, @"""AQL/""" },
        { typeof(string[]), new[] { "a", "b" }, @"[""a"",""b""]" },
        { typeof(List<int>), new List<int> { 101, 104 }, "[101,104]" },
        { typeof(Dictionary<string, int>), new Dictionary<string, int> { ["amount"] = 400 }, @"{""amount"":400}" },
        { typeof(Dictionary<string, object>), new Dictionary<string, object> { ["url"] = "https://example.com", ["from"] = "2026-12-10T08:30:15Z", ["rate"] = 0.21 }, @"{""url"":""https://example.com"",""from"":""2026-12-10T08:30:15Z"",""rate"":0.21}" },
        { typeof(JObject), JObject.Parse(@"{""a"":[1,{""b"":null}],""at"":""2026-12-10T08:30:15Z""}"), @"{""a"":[1,{""b"":null}],""at"":""2026-12-10T08:30:15Z""}" },
        { typeof(List<Request>), Enumerable.Repeat(new Request { Id = 101 }, 2).ToList(), @"[{""Id"":101,""Tags"":[]},{""Id"":101,""Tags"":[]}]" },
        { typeof(Request), new Request { Id = 101, Tags = new() { "urgent" } }, @"{""Id"":101,""Tags"":[""urgent""]}" },
    };

    [Theory]
    [MemberData(nameof(Carried))]
    public async Task ACarriedVariableIsSentAndComesBackWithTheValueItHad(Type type, object? value, string json)
    {
        var resumed = await ThroughARecoveryAsync(type, value);

        Assert.Equal(value?.GetType(), resumed?.GetType());
        Assert.Equivalent(value, resumed, strict: true);
        Assert.Equal(json, SentJson());
    }

    [Fact]
    public async Task ADataTableComesBackWithItsColumnTypes()
    {
        var requests = Requests();

        var resumed = Assert.IsType<DataTable>(await ThroughARecoveryAsync(typeof(DataTable), requests));

        Assert.Equal(
            @"[{""request_id"":101,""decision"":""approved"",""amount"":400.50,""at"":""2026-12-10T08:30:15""},{""request_id"":102,""decision"":null,""amount"":800.0,""at"":null}]",
            SentJson());
        Assert.NotSame(requests, resumed);
        Assert.Equal(ColumnsOf(requests), ColumnsOf(resumed));
        Assert.Equal(
            new[]
            {
                new object[] { 101, "approved", 400.50m, new DateTime(2026, 12, 10, 8, 30, 15) },
                new object[] { 102, DBNull.Value, 800m, DBNull.Value },
            },
            resumed.Rows.Cast<DataRow>().Select(row => row.ItemArray));
    }

    [Fact]
    public async Task AnEmptyDataTableKeepsItsColumns()
    {
        var requests = Requests();
        requests.Clear();

        var resumed = Assert.IsType<DataTable>(await ThroughARecoveryAsync(typeof(DataTable), requests));

        Assert.NotSame(requests, resumed);
        Assert.Empty(resumed.Rows);
        Assert.Equal(new[] { ("request_id", typeof(int)), ("decision", typeof(string)), ("amount", typeof(decimal)), ("at", typeof(DateTime)) }, ColumnsOf(resumed));
    }

    [Fact]
    public async Task WhatReparoReturnsOverridesTheStartValuesKeyByKey()
    {
        var secret = new SecureString();
        reparo.Answer = Recovered(@"{""amount"":500,""requests"":[{""request_id"":103,""decision"":null,""amount"":1,""at"":null}],""password"":""other"",""unknown"":1}");
        var run = await RecoveredRunAsync(
            new VariableState("amount", typeof(int), 400),
            new VariableState("reason", typeof(string), "Within budget"),
            new VariableState("requests", typeof(DataTable), Requests()),
            new VariableState("password", typeof(SecureString), secret));

        Assert.Equal(NextStep.RunFromStart, run.StepFor(Failed));
        Assert.Equal(new[] { "amount", "reason", "requests", "password" }, run.ResumeVariables.Keys);
        Assert.Equal(500, run.ResumeVariables["amount"]);
        Assert.Equal("Within budget", run.ResumeVariables["reason"]);
        Assert.Same(secret, run.ResumeVariables["password"]);
        var requests = Assert.IsType<DataTable>(run.ResumeVariables["requests"]);
        Assert.Equal(ColumnsOf(Requests()), ColumnsOf(requests));
        Assert.Equal(new object[] { 103, DBNull.Value, 1m, DBNull.Value }, Assert.Single(requests.Rows.Cast<DataRow>()).ItemArray);
    }

    [Fact]
    public async Task ADecimalReparoDidntChangeKeepsTheDigitsAFloatLoses()
    {
        reparo.Answer = Recovered(@"{""variable"":12345678901234567000.0}");

        Assert.Equal(12345678901234567890.123456789m, await ThroughARecoveryAsync(typeof(decimal), 12345678901234567890.123456789m));
    }

    public static TheoryData<Type, object?, string> NotConverting => new()
    {
        { typeof(int), 400, @"""4x1""" },
        { typeof(int), 400, "null" },
        { typeof(int), 400, "400.5" },
        { typeof(List<int>), new List<int>(), @"{""4x1"":1}" },
        { typeof(JObject), new JObject(), "[1]" },
        { typeof(DataTable), Requests(), @"[{""request_id"":""4x1""}]" },
        { typeof(DataTable), Requests(), @"{""request_id"":1}" },
        { typeof(DataTable), Requests(), @"[{""request_id"":1,""approver"":""ana""}]" },
    };

    [Theory]
    [MemberData(nameof(NotConverting))]
    public async Task AReturnedValueThatDoesNotConvertRejectsTheContinuation(Type type, object? value, string returned)
    {
        reparo.Answer = Recovered($@"{{""variable"":{returned}}}");
        var run = await RecoveredRunAsync(new VariableState("variable", type, value));
        await run.EndAsync(RunEnd.Failure);

        Assert.Equal(NextStep.RunNextChild, run.StepFor(Failed));
        Assert.Contains(
            $"Warning [Reparo.recovery] Reparo's Continuation can't be followed: the value of Variable 'variable' doesn't convert to {type} (case_id=1, activity_id=Main-ReparoActivity_1, event_id=Main-ReparoEvent_1)",
            logged);
        Assert.Contains("Error [Reparo.run] The run ended: continuation_rejected after Recovery recovery-1 (case_id=1)", logged);
    }

    [Fact]
    public async Task AFinishedProcessTakesNoVariables()
    {
        reparo.Answer = Recovered(@"{""amount"":""4x1""}", processFinished: true);

        var run = await RecoveredRunAsync(new VariableState("amount", typeof(int), 400));

        Assert.Equal(NextStep.SkipRest, run.StepFor(Failed));
    }

    [Fact]
    public void OneWarningAtTheStartNamesTheVariablesKeptLiveAndTheirTypes()
    {
        NewRun().Start(
            new VariableState("amount", typeof(int), 400),
            new VariableState("password", typeof(SecureString), null),
            new VariableState("config", typeof(Dictionary<string, object>), new Dictionary<string, object> { ["retries"] = 3 }));

        Assert.Equal(
            new[] { "Warning [Reparo.run] Reparo can't see or change these Variables: password (System.Security.SecureString), config (System.Collections.Generic.Dictionary`2[System.String,System.Object]) (case_id=1)" },
            logged);
    }

    [Fact]
    public void ARunWhoseVariablesAreAllCarriedStartsWithoutAWarning()
    {
        NewRun().Start(new VariableState("amount", typeof(int), 400));

        Assert.Empty(logged);
    }

    [Fact]
    public void ARunWithoutReparoWarnsOfNoVariables()
    {
        new Run(Process, Model, reparo: null, _ => new Modalities(new FakeModality()), (_, message) => logged.Add(message)).Start(new VariableState("password", typeof(SecureString), null));

        Assert.Empty(logged);
    }

    [Fact]
    public async Task ADataTableKeepsTextThatLooksLikeADateAndEveryDigitOfADecimal()
    {
        var rates = new DataTable { Columns = { { "from", typeof(string) }, { "rate", typeof(decimal) } } };
        rates.Rows.Add("2026-12-10T08:30:15Z", 1.2345678901234567890123m);

        var resumed = Assert.IsType<DataTable>(await ThroughARecoveryAsync(typeof(DataTable), rates));

        Assert.NotSame(rates, resumed);
        Assert.Equal(new object[] { "2026-12-10T08:30:15Z", 1.2345678901234567890123m }, resumed.Rows[0].ItemArray);
    }

    [Fact]
    public async Task ReparoCanChangeOnlyTheTimeZoneOfATextDate()
    {
        reparo.Answer = Recovered(@"{""variable"":""2026-12-10T08:30:15""}");

        Assert.Equal("2026-12-10T08:30:15", await ThroughARecoveryAsync(typeof(string), "2026-12-10T08:30:15Z"));
    }

    private string SentJson() => JsonSerializer.Serialize(Sent.GetProperty("variable"), Unescaped);

    private static IEnumerable<(string, Type)> ColumnsOf(DataTable table) =>
        table.Columns.Cast<DataColumn>().Select(column => (column.ColumnName, column.DataType));

    private async Task<object?> ThroughARecoveryAsync(Type type, object? value)
    {
        var run = await RecoveredRunAsync(new VariableState("variable", type, value));
        Assert.Equal(NextStep.RunFromStart, run.StepFor(Failed));
        return run.ResumeVariables["variable"];
    }

    private async Task<Run> RecoveredRunAsync(params VariableState[] variables)
    {
        var run = NewRun();
        run.EnterEvent(variables);
        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);
        return run;
    }

    private static RecoveryEnd Recovered(string variables, bool processFinished = false) =>
        new(RecoveryEnding.Recovered, new Done("recovery-1", processFinished, Failed, Array.Empty<int>(), JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(variables)!));

    private Run NewRun() => new(Process, Model, reparo, _ => new Modalities(new FakeModality()), (level, message) => logged.Add($"{level} {message}"));

    private static DataTable Requests()
    {
        var requests = new DataTable();
        requests.Columns.Add("request_id", typeof(int));
        requests.Columns.Add("decision", typeof(string));
        requests.Columns.Add("amount", typeof(decimal));
        requests.Columns.Add("at", typeof(DateTime));
        requests.Rows.Add(101, "approved", 400.50m, new DateTime(2026, 12, 10, 8, 30, 15));
        requests.Rows.Add(102, DBNull.Value, 800m, DBNull.Value);
        return requests;
    }

    public sealed class Request
    {
        public int Id { get; set; }

        public List<string> Tags { get; set; } = new();
    }

    public sealed class Batch : List<int>
    {
        public int Id { get; set; }
    }

    public sealed class Approval
    {
        private string? signature;

        public string? Name { get; set; }

        public static Approval By(string name) => new() { Name = name, signature = name };

        public bool IsApproved() => signature is not null;
    }

    public sealed class Counter
    {
        private int next;

        public int Seen => next;

        public static Counter At(int next) => new() { next = next };
    }
}
