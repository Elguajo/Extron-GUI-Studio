using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;
using Extron.Studio.Windows;

internal static partial class Program
{
    // About Studio (05-072)
    static void CheckAbout()
    {
        var window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        T Part<T>(string name) => (T)window.FindName(name);
        void Settle() { window.UpdateLayout(); window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); }
        string Words(string name) { var block = Part<TextBlock>(name); return new TextRange(block.ContentStart, block.ContentEnd).Text; }
        IEnumerable<Hyperlink> Links() => new[] { "AboutLinks", "AboutCredit" }.SelectMany(name => Part<TextBlock>(name).Inlines.OfType<Hyperlink>());
        void Press(Key key)
        {
            window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            Settle();
        }
        var opened = new List<string>();
        var copied = new List<string>();
        window.OpenAddress = opened.Add;
        window.PutOnClipboard = copied.Add;
        string version = EditorWindow.AppVersion;

        window.CommandOf("About").Run();
        Settle();
        Check(window.AboutOpen && !Part<Menu>("TopMenu").IsEnabled && Part<Button>("CloseButton").IsEnabled && Part<Image>("AboutIcon").Source == window.Icon &&
            Part<TextBlock>("AboutVersion").Text == version, "about: over the editor, with the icon chosen in Settings and the version");
        Check(Words("AboutCredit").StartsWith("Based on PopkaStudio by PopaSpinka") && Words("AboutCredit").Contains("Not affiliated") &&
            Words("AboutLinks") == "Website  ·  GitHub  ·  MIT license", "about: whose work it is and where to go");
        foreach (var link in Links().ToList()) link.DoClick();
        Check(window.AboutOpen && string.Join(" ", opened) ==
            "https://elguajo.github.io/Extron-GUI-Studio/ https://github.com/Elguajo/Extron-GUI-Studio https://github.com/Elguajo/Extron-GUI-Studio/blob/main/LICENSE https://github.com/PopaSpinka/PopkaStudio",
            "about: each link opens its page and the window stays");

        var copy = Part<Button>("AboutCopy");
        void Copy() { copy.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Settle(); }
        string name = AutomationProperties.GetName(copy);
        Copy();
        Check(name == "Copy " + version && copied.SequenceEqual(["Extron GUI Studio " + version]) && AutomationProperties.GetName(copy) == "Copied: " + version,
            "about: a click on the version copies it for a report and says so");
        window.PutOnClipboard = _ => throw new COMException();
        Copy();
        string busy = Part<TextBlock>("AboutVersion").Text;
        window.PutOnClipboard = copied.Add;
        Copy();
        Check(busy == Loc.T("CopyFailed") && Part<TextBlock>("AboutVersion").Text == version && copied.Count == 2, "about: a busy clipboard is said, the next click copies");

        Press(Key.D2);
        bool waits = window.AboutOpen;
        Press(Key.Escape);
        Check(waits && !window.AboutOpen && Part<Menu>("TopMenu").IsEnabled, "about: the editor's keys wait, Esc closes it");
        window.ShowAbout(true);
        Settle();
        Check(Part<TextBlock>("AboutVersion").Text == version && AutomationProperties.GetName(copy) == name, "about: opened again it offers the copy again");
        ((Border)Part<Grid>("AboutLayer").Children[0]).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.MouseDownEvent });
        Check(!window.AboutOpen, "about: a click beside it closes it");

        Loc.Instance.Language = "ru";
        window.ShowAbout(true);
        Settle();
        Check(Words("AboutCredit").StartsWith("Основано на PopkaStudio") && Words("AboutLinks") == "Сайт  ·  GitHub  ·  Лицензия MIT", "about: in Russian too");
        Loc.Instance.Language = "en";
        window.Close();
    }
}
