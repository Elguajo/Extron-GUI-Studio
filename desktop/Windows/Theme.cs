using System.Windows;
using Jilo.Studio.Canvas;

namespace Jilo.Studio.Windows;

// The editor's colours (05-049): one of Themes/*.xaml on the application, where menus and popups find them too, for they
// are outside the window's tree. Everything takes them by reference, so a switch repaints what is open and changes
// nothing else. The project's own colours and its GDL do not depend on the theme.
public static class Theme
{
    public const string Default = "dark";
    public static IReadOnlyList<string> Names { get; } = [Default, "light"];
    public static string Name { get; private set; } = "";
    public static bool IsLight => Name == "light";
    public static event Action? Changed;  // for what is not drawn by WPF: the canvas and Windows' frame

    private static ResourceDictionary? shown;

    public static void Apply(string name)
    {
        if (name == Name) return;
        if (!Names.Contains(name)) throw new ArgumentException($"Unknown theme '{name}'.", nameof(name));
        var next = new ResourceDictionary { Source = new Uri($"/{typeof(Theme).Assembly.GetName().Name};component/Themes/{(name == "light" ? "Light" : "Dark")}.xaml", UriKind.Relative) };
        var all = Application.Current.Resources.MergedDictionaries;
        if (shown is not null && all.IndexOf(shown) is >= 0 and var at) all[at] = next; else all.Add(next);
        shown = next;
        Name = name;
        Palette.Use(IsLight ? CanvasColors.Light : CanvasColors.Dark);
        Changed?.Invoke();
    }

    // A colour by reference, for an element made in code
    public static T Themed<T>(this T element, DependencyProperty property, string key) where T : FrameworkElement
    {
        element.SetResourceReference(property, key);
        return element;
    }
}
