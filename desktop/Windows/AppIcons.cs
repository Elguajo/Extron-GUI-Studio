using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Editor.Windows;

public sealed record AppIcon(string Name, ImageSource Image);

public static class AppIcons
{
    // An edition has one icon of its own, or several looks of it (Product.Icons)
    private static readonly IReadOnlyList<string> Names = Edition.Current.Icons is { Count: > 0 } icons ? icons : [Edition.Current.Name];
    public static readonly string Default = Names[0];

    public static bool IsSupported(string? name) => Names.Contains(name);

    private static AppIcon[]? options;
    public static IReadOnlyList<AppIcon> Options => options ??= Names.Select(Load).ToArray();

    public static AppIcon Find(string? name) => Options.FirstOrDefault(icon => icon.Name == name) ?? Options[0];

    private static AppIcon Load(string name)
    {
        var uri = new Uri($"pack://application:,,,/{typeof(AppIcons).Assembly.GetName().Name};component/Edition/{(name == Default ? "app" : $"icons/{name}")}.ico");
        var decoder = BitmapDecoder.Create(uri, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var image = decoder.Frames.MaxBy(frame => frame.PixelWidth)!;
        image.Freeze();
        return new AppIcon(name, image);
    }
}
