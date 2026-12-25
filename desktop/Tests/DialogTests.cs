using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;
using Extron.Studio.Core;
using Extron.Studio.Windows;

internal static partial class Program
{
    static void CheckDialogs(string dir)
    {
        // The system box draws Windows XP's buttons in a WPF app without a manifest; every question is the app's own
        using (var pe = new PEReader(File.OpenRead(typeof(EditorWindow).Assembly.Location)))
        {
            var meta = pe.GetMetadataReader();
            Check(meta.TypeReferences.All(h => meta.GetString(meta.GetTypeReference(h).Name) != "MessageBox"),
                "the app never opens a system message box");
        }

        var file = Path.Combine(dir, "Dialogs.studio.json");
        var window = new EditorWindow(null) { ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        window.CreateProject(file, "tlp-pro-300m-portrait");
        string disk = File.ReadAllText(file);
        window.Session.AddScreen(false);
        var root = (Grid)window.Content;
        int children = root.Children.Count;

        bool asked = false;
        Answer(window.Close, dialog =>
        {
            asked = dialog.Owner == window && root.Children.Count == children + 1 &&
                Label(dialog, "PrimaryButton") == Loc.T("SaveNow") && Label(dialog, "SecondaryButton") == Loc.T("DontSave") &&
                Label(dialog, "CancelButton") == Loc.T("Cancel");
            dialog.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(dialog)!, 0, Key.Escape)
            { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        });
        Check(asked, "closing with changes asks in the app's dialog over the dimmed window");
        Check(window.IsVisible && window.Modified && root.Children.Count == children && File.ReadAllText(file) == disk,
            "Esc keeps the window, the changes and the file");

        Answer(window.Close, dialog => Press(dialog, "PrimaryButton"));
        Check(!window.IsVisible && File.ReadAllText(file) != disk, "Save writes the file and closes");

        disk = File.ReadAllText(file);
        window = new EditorWindow(null) { ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        window.Open(file);
        window.Session.AddScreen(false);
        Answer(window.Close, dialog => Press(dialog, "SecondaryButton"));
        Check(!window.IsVisible && File.ReadAllText(file) == disk && Directory.GetFiles(dir, ".Dialogs.*.draft").Length == 0,
            "Don't save closes, keeps the file and drops the draft");

        using (var crashed = ProjectFile.Open(file)) crashed.KeepDraft(crashed.Saved.WithOfflinePage(true));
        window = new EditorWindow(null) { ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        Answer(() => window.Open(file), dialog => Press(dialog, "CancelButton"));
        Check(!window.Modified && window.Recovered.Count == 1, "Later keeps the recovered draft");
        Answer(() => window.Open(file), dialog => Press(dialog, "SecondaryButton"));
        Check(!window.Modified && window.Recovered.Count == 0 && Directory.GetFiles(dir, ".Dialogs.*.draft").Length == 0,
            "Delete draft removes it");

        // About (05-072): the version, whose work it is and where to go
        var opened = new List<string>();
        window.OpenAddress = opened.Add;
        string text = "", names = "";
        bool open = false, first = false;
        Answer(() => window.CommandOf("About").Run(), dialog =>
        {
            var message = (TextBlock)dialog.FindName("Message");
            var links = message.Inlines.OfType<Hyperlink>().ToList();
            text = dialog.Words;
            names = string.Join(", ", links.Select(link => ((Run)link.Inlines.FirstInline).Text));
            first = ((Button)dialog.FindName("PrimaryButton")).IsKeyboardFocused || !dialog.IsActive;
            foreach (var link in links) link.DoClick();
            open = dialog.IsVisible;
            Press(dialog, "PrimaryButton");
        });
        Check(text.StartsWith(Loc.Format("Version", EditorWindow.AppVersion)) && text.Contains("PopkaStudio by PopaSpinka") && text.Contains("not affiliated") && !text.Contains('{'),
            "about: the version first, then whose work it is, all of it for Ctrl+C");
        Check(names == "PopkaStudio, MIT license, Project website, GitHub" && first && open && string.Join(" ", opened) ==
            "https://github.com/PopaSpinka/PopkaStudio https://github.com/Elguajo/Extron-GUI-Studio/blob/main/LICENSE https://elguajo.github.io/Extron-GUI-Studio/ https://github.com/Elguajo/Extron-GUI-Studio",
            "about: each link opens its page and the dialog stays");
        Loc.Instance.Language = "ru";
        Answer(() => window.CommandOf("About").Run(), dialog =>
        {
            text = dialog.Words;
            Press(dialog, "PrimaryButton");
        });
        Loc.Instance.Language = "en";
        Check(text.Contains("Основано на PopkaStudio") && text.Contains("Лицензия MIT") && !text.Contains('{'), "about: in Russian too");
        window.Close();

        using (var crashed = ProjectFile.Open(file)) crashed.KeepDraft(crashed.Saved.WithOfflinePage(true));
        window = new EditorWindow(null) { ShowActivated = false, ShowInTaskbar = false };
        bool shown = false;
        Answer(() => { window.Start(file); window.Dispatcher.Invoke(() => { }, DispatcherPriority.SystemIdle); }, dialog =>
        {
            shown = IsWindowVisible(new System.Windows.Interop.WindowInteropHelper(window).Handle);
            Press(dialog, "SecondaryButton");
        });
        Check(shown && !window.Modified && window.Recovered.Count == 0, "a draft found at start is asked about over the editor, once");
        window.Close();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);

    // The action stops inside ShowDialog; the answer is posted first and runs there
    static void Answer(Action open, Action<Dialog> answer)
    {
        bool answered = false;
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            answered = true;
            answer(PresentationSource.CurrentSources.OfType<PresentationSource>().Select(s => s.RootVisual).OfType<Dialog>().Single());
        });
        open();
        Check(answered, "the dialog was shown");
    }

    static string? Label(Dialog dialog, string button) => ((Button)dialog.FindName(button)).Content as string;

    static void Press(Dialog dialog, string button) =>
        ((Button)dialog.FindName(button)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
}
