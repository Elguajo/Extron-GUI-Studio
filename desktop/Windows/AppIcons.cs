using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Extron.Studio.Windows;

public sealed record AppIcon(string Name, ImageSource Image);

public static class AppIcons
{
    public const string Default = "Outline";
    private static readonly string[] Names = [Default, "Frost", "Indigo", "Ceramic", "Fluent"];

    public static bool IsSupported(string? name) => Names.Contains(name);

    private static AppIcon[]? options;
    public static IReadOnlyList<AppIcon> Options => options ??= Names.Select(Load).ToArray();

    public static AppIcon Find(string? name) => Options.FirstOrDefault(icon => icon.Name == name) ?? Options[0];

    private static AppIcon Load(string name)
    {
        var uri = new Uri($"pack://application:,,,/Extron.Studio;component/Assets/Icons/{name}.ico");
        var decoder = BitmapDecoder.Create(uri, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var image = decoder.Frames.MaxBy(frame => frame.PixelWidth)!;
        image.Freeze();
        return new AppIcon(name, image);
    }
}
