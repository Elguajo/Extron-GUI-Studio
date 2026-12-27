using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Editor.Windows;

public sealed record AppIcon(string Name, ImageSource Image);

public static class AppIcons
{
    // Each edition has one icon of its own
    public static readonly string Default = Edition.Current.Name;
    private static readonly string[] Names = [Default];

    public static bool IsSupported(string? name) => Names.Contains(name);

    private static AppIcon[]? options;
    public static IReadOnlyList<AppIcon> Options => options ??= Names.Select(Load).ToArray();

    public static AppIcon Find(string? name) => Options.FirstOrDefault(icon => icon.Name == name) ?? Options[0];

    private static AppIcon Load(string name)
    {
        var uri = new Uri($"pack://application:,,,/{typeof(AppIcons).Assembly.GetName().Name};component/Edition/app.ico");
        var decoder = BitmapDecoder.Create(uri, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var image = decoder.Frames.MaxBy(frame => frame.PixelWidth)!;
        image.Freeze();
        return new AppIcon(name, image);
    }
}
