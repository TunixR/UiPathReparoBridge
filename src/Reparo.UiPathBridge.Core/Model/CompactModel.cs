using System.Text.Encodings.Web;
using System.Text.Json;

namespace Reparo.UiPathBridge.Core;

internal static class CompactModel
{
    private static readonly JsonSerializerOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Of(BlockDefinition process) =>
        string.Join('\n', process.Events.Select(block => $"  {block.Id} {JsonSerializer.Serialize(block.Name, Readable)}").Prepend($"process {process.Name}"));
}
