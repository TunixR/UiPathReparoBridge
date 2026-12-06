using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using static Reparo.UiPathBridge.Core.Vision.NativeMethods;

namespace Reparo.UiPathBridge.Core.Vision;

internal static class Jpeg
{
    private const long Quality = 85;

    /// <summary>The monitor as it shows now, the pointer drawn in, or null when Windows lets nothing be captured.</summary>
    public static byte[]? Of(Display display)
    {
        using var bitmap = new Bitmap(display.Width, display.Height, PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            var target = graphics.GetHdc();
            var screen = GetDC(IntPtr.Zero);
            try
            {
                // CAPTUREBLT takes layered windows too, such as menus, tooltips and toasts.
                if (!BitBlt(target, 0, 0, display.Width, display.Height, screen, display.Left, display.Top, SourceCopy | CaptureLayeredWindows))
                {
                    return null;
                }

                DrawPointer(target, display);
            }
            finally
            {
                _ = ReleaseDC(IntPtr.Zero, screen);
                graphics.ReleaseHdc(target);
            }
        }

        return Encoded(bitmap);
    }

    public static byte[] Blank(int width, int height)
    {
        using var bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb);
        return Encoded(bitmap);
    }

    private static void DrawPointer(IntPtr target, Display display)
    {
        var cursor = new CursorInfo { Size = Marshal.SizeOf<CursorInfo>() };
        if (!GetCursorInfo(ref cursor) || (cursor.Flags & CursorShowing) == 0 || !GetIconInfo(cursor.Cursor, out var icon))
        {
            return;
        }

        _ = DeleteObject(icon.Mask);
        _ = DeleteObject(icon.Color);
        var x = cursor.Position.X - display.Left - icon.HotspotX;
        var y = cursor.Position.Y - display.Top - icon.HotspotY;
        _ = DrawIconEx(target, x, y, cursor.Cursor, 0, 0, 0, IntPtr.Zero, DrawNormal);
    }

    private static byte[] Encoded(Bitmap bitmap)
    {
        var codec = ImageCodecInfo.GetImageEncoders().First(encoder => encoder.FormatID == ImageFormat.Jpeg.Guid);
        using var parameters = new EncoderParameters(1);
        using var quality = new EncoderParameter(Encoder.Quality, Quality);
        parameters.Param[0] = quality;
        using var stream = new MemoryStream();
        bitmap.Save(stream, codec, parameters);
        return stream.ToArray();
    }
}
