using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Editor.Windows;

// The arrow with a second one under it: a drag from here pulls out a copy, as Alt shows it in Figma (05-139). Windows has
// no such cursor. It is made of the user's own arrow, so it keeps the look and the size chosen in the settings of Windows.
internal static class CopyCursor
{
    private const int Arrow = 32512;  // IDC_ARROW
    private static Cursor? made;

    public static Cursor Shown => made ??= Make() ?? Cursors.Arrow;

    // null: Windows gave no arrow in colors, and the plain one stays
    private static Cursor? Make()
    {
        // Windows enlarges a program's cursors by the same rule as this one, so the picture is taken in the size it has here
        nint arrow = LoadCursor(0, Arrow);
        if (arrow == 0 || !GetIconInfo(arrow, out var info)) return null;
        try
        {
            // An arrow that inverts what is under it has no colors to draw twice
            if (info.Color == 0) return null;
            var front = Imaging.CreateBitmapSourceFromHIcon(arrow, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            int width = front.PixelWidth, height = front.PixelHeight;
            var two = new DrawingVisual();
            using (var draw = two.RenderOpen())
            {
                // Whole pixels, or it is blurred. The arrow takes the upper left part, so there is room for both
                draw.DrawImage(Inverted(front), new(Math.Round(width * .25), Math.Round(height * .16), width, height));
                draw.DrawImage(front, new(0, 0, width, height));
            }
            var picture = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            picture.Render(two);
            return new Cursor(Written(picture, info.X, info.Y));
        }
        finally
        {
            DeleteObject(info.Mask);
            DeleteObject(info.Color);
        }
    }

    private static byte[] Pixels(BitmapSource picture)
    {
        var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4];
        new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, picture.PixelWidth * 4, 0);
        return pixels;
    }

    // Black with a white edge under the white one with a black edge: two alike run together
    private static BitmapSource Inverted(BitmapSource picture)
    {
        var pixels = Pixels(picture);
        for (int i = 0; i < pixels.Length; i++)
            if (i % 4 != 3) pixels[i] = (byte)(255 - pixels[i]);
        return BitmapSource.Create(picture.PixelWidth, picture.PixelHeight, 96, 96, PixelFormats.Bgra32, null, pixels, picture.PixelWidth * 4);
    }

    // A .cur of one picture: its header, then a bitmap with an empty mask, the lines from the bottom up
    private static MemoryStream Written(BitmapSource picture, int x, int y)
    {
        int width = picture.PixelWidth, height = picture.PixelHeight, mask = (width + 31) / 32 * 4 * height;
        var pixels = Pixels(picture);
        var file = new MemoryStream();
        using var write = new BinaryWriter(file, System.Text.Encoding.UTF8, leaveOpen: true);
        foreach (short part in new short[] { 0, 2, 1 }) write.Write(part);
        write.Write((byte)(width > 255 ? 0 : width));
        write.Write((byte)(height > 255 ? 0 : height));
        write.Write((short)0);
        write.Write((short)x);
        write.Write((short)y);
        write.Write(40 + pixels.Length + mask);
        write.Write(22);
        write.Write(40);
        write.Write(width);
        write.Write(height * 2);
        write.Write((short)1);
        write.Write((short)32);
        foreach (int part in new[] { 0, pixels.Length + mask, 0, 0, 0, 0 }) write.Write(part);
        for (int row = height - 1; row >= 0; row--) write.Write(pixels, row * width * 4, width * 4);
        write.Write(new byte[mask]);
        write.Flush();
        file.Position = 0;
        return file;
    }

    [StructLayout(LayoutKind.Sequential)] private struct IconInfo { public int Icon, X, Y; public nint Mask, Color; }

    [DllImport("user32.dll", EntryPoint = "LoadCursorW")] private static extern nint LoadCursor(nint module, nint name);
    [DllImport("user32.dll")] private static extern bool GetIconInfo(nint icon, out IconInfo info);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint item);
}
