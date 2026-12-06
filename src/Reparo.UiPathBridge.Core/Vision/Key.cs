namespace Reparo.UiPathBridge.Core.Vision;

/// <summary>A whole key: Windows tells right Ctrl from left Ctrl, or an arrow from the number pad's, only by <see cref="Extended"/>.</summary>
internal readonly record struct Key(ushort VirtualKey, bool Extended = false)
{
    public static readonly Key Enter = new(0x0D);
    public static readonly Key Tab = new(0x09);
    public static readonly Key LeftControl = new(0xA2);
    public static readonly Key V = new(0x56);
}
