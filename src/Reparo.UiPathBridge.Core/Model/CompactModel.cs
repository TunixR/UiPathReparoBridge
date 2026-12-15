using System.Text.Encodings.Web;
using System.Text.Json;

namespace Reparo.UiPathBridge.Core;

internal static class CompactModel
{
    private static readonly JsonSerializerOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Of(BlockDefinition process) =>
        string.Join('\n', Outline(process.Children, 1).Prepend($"process {process.Name}"));

    private static IEnumerable<string> Outline(IEnumerable<BlockDefinition> blocks, int depth) =>
        blocks.SelectMany(block => LinesOf(block, depth));

    private static IEnumerable<string> LinesOf(BlockDefinition block, int depth)
    {
        var indent = new string(' ', 2 * depth);
        return block.Shape switch
        {
            Shape.Sequence => Outline(block.Children, depth),
            Shape.Event => new[] { $"{indent}{block.Id} {Quoted(block.Name)}" },
            Shape.While => Outline(block.Children, depth + 1).Prepend($"{indent}while {block.Id} {Quoted(block.Name)}"),
            Shape.DoWhile => Outline(block.Children, depth + 1).Prepend($"{indent}do {block.Id} {Quoted(block.Name)}").Append($"{indent}while"),
            Shape.ForEach => Outline(block.Children, depth + 1).Prepend($"{indent}for {block.Id}: {block.ForEach!.Item} in {block.ForEach.Over}"),
            Shape.Choice => block.Arms.SelectMany(ArmLines).Prepend($"{indent}if {block.Id} {Quoted(block.Name)}"),
        };

        IEnumerable<string> ArmLines(Arm arm, int index) => index == 0 || arm.Blocks.Count == 0
            ? Outline(arm.Blocks, depth + 1)
            : Outline(arm.Blocks, depth + 1).Prepend($"{indent}{arm.Label.ToLowerInvariant()}");
    }

    private static string Quoted(string name) => JsonSerializer.Serialize(name, Readable);
}
