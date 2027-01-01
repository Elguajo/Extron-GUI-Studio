using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Editor.Windows;

internal static partial class Program
{
    private const string NotesSample = """
        # Release notes

        [Home](README.md)

        ## 9.2.0 · Next · Unreleased

        Not out yet.

        ## 9.1.0 · Key object and menu · 2027-01-02

        **Dev v9.1.0-preview for Windows x64** · [Installer](https://example.com)

        Line up a row by **one** button.

        The installer is unsigned.

        ### Arrange by a [key object](docs/a.md)

        Select several and **Alt+click** one.

        ![A picture](docs/a.gif)

        - **Release it** with `Esc`. [Details](docs/a.md) · [Manual](docs/b.md)
        - Or tell
          [us](https://example.com/issues) about it.

        [Details and tests](docs/a.md) · [Manual](docs/b.md)

        ### Only a link

        [Details](docs/a.md)

        ### Checked for this release

        3,928 checks.

        ### Every change since 9.0

        | Change | Commit |
        | --- | --- |
        | One | [1](https://example.com) |

        ## 9.0.0-dev · First · 2026-12-01

        The first one.

        ### Before you rely on it

        Keep copies.

        **Checked.** All of it.

        Still open: a second monitor.
        """;

    // What's new (05-142)
    static void CheckWhatsNew()
    {
        var all = ReleaseNotes.Read(NotesSample);
        var main = all[1];
        Check(all.Count == 3 && all[0] is { Version: "9.2.0", Date: null, Lead: "Not out yet." } && main is { Name: "Key object and menu", Lead: "Line up a row by **one** button." } && main.Date == new DateOnly(2027, 1, 2),
            "what's new: the version, its name, the day and the paragraph that sums it up");
        Check(main.Topics.Single() is { Title: "Arrange by a key object" } topic && topic.Blocks.SequenceEqual([new(false, "Select several and **Alt+click** one."),
            new(true, "**Release it** with Esc."), new(true, "Or tell us about it.")]), "what's new: no pictures, links, checks and commits");
        Check(all[2].Topics.Single().Blocks.SequenceEqual([new(false, "Keep copies.")]), "what's new: what was not tested yet stays in the full notes");
        Check(ReadSame(NotesSample.ReplaceLineEndings("\r\n")), "what's new: the line ends of Windows too");
        Check(ReleaseNotes.Of("9.1.0-preview.3", all) == main && ReleaseNotes.Of("9.0.0-dev", all) == all[2] && ReleaseNotes.Of("9.2.0-preview", all) == all[0] && ReleaseNotes.Of("0.1.0-other", all) == main && ReleaseNotes.Of("1.0", []) is null,
            "what's new: the notes of this version, in a build between releases the last ones");
        bool ReadSame(string text) => ReleaseNotes.Read(text).Select(Said).SequenceEqual(all.Select(Said));
        CheckOwnNotes();

        var own = ReleaseNotes.All;
        var saved = Loc.Instance.Language;
        ReleaseNotes.All = [];
        var window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false, Width = 960, Height = 600 };
        try
        {
            window.Show();
            T Part<T>(string name) => (T)window.FindName(name);
            void Settle() { window.UpdateLayout(); window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); }
            void Press(Key key)
            {
                window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                Settle();
            }
            var version = Part<Button>("HomeVersion");
            string text = Edition.Name + " " + EditorWindow.AppVersion;
            string Chosen() => AutomationProperties.GetName(Part<StackPanel>("WhatsNewVersions").Children.OfType<RadioButton>().Single(row => row.IsChecked == true));
            window.ShowWelcome();
            window.ShowWhatsNew(true);
            Check(!window.WhatsNewOpen && !version.IsEnabled && Part<TextBlock>("HomeVersionText").Text == text && !window.CommandOf("WhatsNew").Can, "what's new: without notes the version is only said");

            ReleaseNotes.All = all;
            Loc.Instance.Language = "ru";
            Loc.Instance.Language = "en";
            Settle();
            Check(version.IsEnabled && (string)version.ToolTip == "What's new" && AutomationProperties.GetName(version) == text + ", What's new" && window.CommandOf("WhatsNew").Can, "what's new: the version on the Home page leads to it");
            version.Focus();
            version.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Settle();
            var scroll = Part<ScrollViewer>("WhatsNewScroll");
            Check(window.WhatsNewOpen && Chosen() == "Version 9.1.0, January 2, 2027" && Part<TextBlock>("WhatsNewName").Text == "Key object and menu" && FocusManager.GetFocusedElement(window) == scroll,
                "what's new: a click opens it, the keys scroll it");
            var words = Part<StackPanel>("WhatsNewTopics").Children.OfType<TextBlock>().ElementAt(1).Inlines.OfType<Run>().ToList();
            Check(string.Concat(words.Select(run => run.Text)) == "Select several and Alt+click one." && words.Where(run => run.Foreground == window.FindResource("Text")).Select(run => run.Text).SequenceEqual(["Alt+click"]),
                "what's new: the words marked in the notes are brighter");
            var versions = Part<StackPanel>("WhatsNewVersions").Children.OfType<RadioButton>().ToList();
            Check(versions.Count == 2, "what's new: this version and the one before it, not the one being written");
            versions[1].IsChecked = true;
            Settle();
            Check(Chosen() == "Version 9.0.0-dev, December 1, 2026" && Part<TextBlock>("WhatsNewName").Text == "First", "what's new: an earlier version is a click away");
            var opened = new List<string>();
            window.OpenAddress = opened.Add;
            Part<TextBlock>("WhatsNewAll").Inlines.OfType<Hyperlink>().Single().DoClick();
            Check(window.WhatsNewOpen && opened.SequenceEqual([Edition.Current.Links.Repository + "/blob/main/RELEASE_NOTES.md"]), "what's new: a link to all the notes, and the window stays");
            Press(Key.D2);
            bool waits = window.WhatsNewOpen;
            Press(Key.Escape);
            Check(waits && !window.WhatsNewOpen && window.WelcomeOpen && FocusManager.GetFocusedElement(window) == version, "what's new: Esc closes it, the keys go back to the version");

            window.CommandOf("WhatsNew").Run();
            Settle();
            ((Border)Part<Grid>("WhatsNewLayer").Children[0]).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.MouseDownEvent });
            Settle();
            Check(!window.WhatsNewOpen && FocusManager.GetFocusedElement(window) == Part<UIElement>("HomeScroll"), "what's new: from the menu too, a click beside it closes it");
            Loc.Instance.Language = "ru";
            window.ShowWhatsNew(true);
            Settle();
            Check(Chosen() == "Версия 9.1.0, 2 января 2027", "what's new: in Russian the day is Russian, and it opens at this version again");
            Part<Button>("WhatsNewClose").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Check(!window.WhatsNewOpen, "what's new: the cross closes it");
            Loc.Instance.Language = "en";

            // A long text scrolls inside the smallest editor, and starts at its top again
            var many = Enumerable.Range(0, 20).Select(i => new NoteTopic("Topic " + i, [new(true, string.Concat(Enumerable.Repeat("Words of a long point. ", 12)))])).ToList();
            ReleaseNotes.All = [main with { Topics = many }];
            window.ShowWhatsNew(true);
            Settle();
            var card = Part<Border>("WhatsNewCard");
            bool fits = card.ActualHeight <= ((FrameworkElement)card.Parent).ActualHeight - 31 && scroll.ScrollableHeight > 0 && scroll.ScrollableWidth == 0;
            scroll.ScrollToBottom();
            Settle();
            window.ShowWhatsNew(false);
            window.ShowWhatsNew(true);
            Settle();
            Check(fits && scroll.VerticalOffset == 0, $"what's new: a long text scrolls in the smallest editor and opens at its top ({card.ActualHeight:0.##} of {((FrameworkElement)card.Parent).ActualHeight:0.##}, {scroll.ScrollableWidth:0} aside, at {scroll.VerticalOffset:0} of {scroll.ScrollableHeight:0})");
            window.ShowWhatsNew(false);
        }
        finally
        {
            ReleaseNotes.All = own;
            Loc.Instance.Language = saved;
            window.Close();
        }
    }

    static string Said(ReleaseNotes notes) => string.Join("\n", notes.Topics.SelectMany(topic => topic.Blocks.Select(block => $"{topic.Title}|{block.Point}|{block.Text}")).Prepend($"{notes.Version}|{notes.Name}|{notes.Date}|{notes.Lead}"));

    // The product's own notes, in the build that has them. EDITOR_SHOTS names a folder for pictures of the window.
    static void CheckOwnNotes()
    {
        if (ReleaseNotes.All is not { Count: > 0 } all) return;
        var odd = all.Where(notes => notes.Lead == "" || Regex.IsMatch(Said(notes), @"\]\(|!\[|`|^\s*[|#>]|\]\[", RegexOptions.Multiline) || Said(notes).Split('\n').Any(line => (line.Split("**").Length & 1) == 0))
            .Select(notes => notes.Version).ToList();
        Check(odd.Count == 0, $"what's new: all {all.Count} releases of {Edition.Name} read without marks of Markdown {string.Join(", ", odd)}");
        if (Environment.GetEnvironmentVariable("EDITOR_SHOTS") is not { Length: > 0 } to) return;
        Directory.CreateDirectory(to);
        foreach (string theme in Theme.Names)
            foreach (string language in Loc.Languages)
            {
                var window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false, Width = 1200, Height = 800 };
                window.Show();
                Theme.Apply(theme);
                Loc.Instance.Language = language;
                window.ShowWelcome();
                void Shot(string name)
                {
                    window.UpdateLayout();
                    window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                    var root = (FrameworkElement)window.FindName("TopRoot");
                    var image = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                    image.Render(root);
                    var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } };
                    using var stream = File.Create(Path.Combine(to, $"{theme}-{language}-{name}.png"));
                    png.Save(stream);
                }
                Shot("home");
                window.ShowWhatsNew(true);
                ((UIElement)window.FindName("WhatsNewLayer")).BeginAnimation(UIElement.OpacityProperty, null);
                Shot("new");
                window.Close();
            }
        Theme.Apply(Theme.Default);
        Loc.Instance.Language = "en";
    }
}
