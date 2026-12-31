namespace Reparo.UiPathBridge.Core;

public sealed record Observation(string? Text, byte[]? Jpeg)
{
    public bool ShowsTheSameAs(Observation other) =>
        Text == other.Text && Jpeg.AsSpan().SequenceEqual(other.Jpeg);
}
