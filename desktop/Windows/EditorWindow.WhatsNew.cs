using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;

namespace Editor.Windows;

// What's new (05-142): the release notes over the editor, in the form of Settings. On the left this version and the ones
// before it, on the right what the chosen one brought. The version on the Home page opens it, and Help.
public partial class EditorWindow
{
    private bool fromVersion;  // opened by the version on the Home page, and the keys go back to it

    public bool WhatsNewOpen => WhatsNewLayer.Visibility == Visibility.Visible;
    private static ReleaseNotes? Notes => ReleaseNotes.Of(AppVersion, ReleaseNotes.All);

    private void LabelVersion()
    {
        string version = $"{Edition.Name} {AppVersion}";
        HomeVersionText.Text = updateOpen ? AppVersion : version;  // beside the open Update there is room for the number alone
        // Without notes it is only the version
        HomeVersion.IsEnabled = Notes is not null;
        AutomationProperties.SetName(HomeVersion, Notes is null ? version : $"{version}, {Loc.T("WhatsNew")}");
    }

    private void HomeVersionClick(object sender, RoutedEventArgs e)
    {
        fromVersion = true;
        commands["WhatsNew"].Run();
    }

    public void ShowWhatsNew(bool show)
    {
        if (show == WhatsNewOpen || show && Notes is null) return;
        if (show)
        {
            ListVersions(Notes!);
        }
        ShowLayer(WhatsNewLayer, WhatsNewScale, show);
        if (show) { WhatsNewScroll.Focus(); return; }  // the keys scroll it
        if (fromVersion) HomeVersion.Focus(); else if (WelcomeOpen) HomeScroll.Focus(); else Surface.Focus();
        fromVersion = false;
    }

    // Not what is newer: a build before the release carries notes that are still being written
    private void ListVersions(ReleaseNotes own)
    {
        FillLinks(WhatsNewAll, "{0}", (Loc.T("WhatsNewAll"), Links.Repository + "/blob/main/RELEASE_NOTES.md"));
        WhatsNewVersions.Children.Clear();
        foreach (var notes in ReleaseNotes.All.SkipWhile(notes => notes != own))
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Children = { new TextBlock { Text = notes.Version, MinWidth = 60, VerticalAlignment = VerticalAlignment.Center } } };
            string name = Loc.Format("WhatsNewVersion", notes.Version);
            if (notes.Date is { } date)
            {
                row.Children.Add(new TextBlock { Text = Day(date, "MMM d, yyyy", "d MMM yyyy"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center }.Themed(TextBlock.ForegroundProperty, "Dim"));
                name += ", " + Day(date, "MMMM d, yyyy", "d MMMM yyyy");
            }
            var choice = new RadioButton { Style = (Style)FindResource("NavItem"), GroupName = "WhatsNew", Content = row };
            AutomationProperties.SetName(choice, name);
            choice.Checked += (_, _) => Write(notes);
            // The arrows choose, as in a list
            choice.GotKeyboardFocus += (_, _) => choice.IsChecked = true;
            WhatsNewVersions.Children.Add(choice);
        }
        ((RadioButton)WhatsNewVersions.Children[0]).IsChecked = true;
    }

    private static string Day(DateOnly date, string en, string ru) =>
        Loc.Instance.Language == "ru" ? date.ToString(ru, CultureInfo.GetCultureInfo("ru-RU")) : date.ToString(en, CultureInfo.GetCultureInfo("en-US"));

    private void Write(ReleaseNotes notes)
    {
        WhatsNewName.Text = notes.Name;
        WhatsNewLead.Inlines.Clear();
        WriteText(WhatsNewLead, notes.Lead);
        WhatsNewTopics.Children.Clear();
        foreach (var topic in notes.Topics)
        {
            var title = new TextBlock { Text = topic.Title, Style = (Style)FindResource("H2"), TextWrapping = TextWrapping.Wrap, Margin = new(0, 18, 0, 0) };
            AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level2);
            WhatsNewTopics.Children.Add(title);
            for (int i = 0; i < topic.Blocks.Count; i++)
            {
                var text = new TextBlock { FontSize = 12, LineHeight = 17, TextWrapping = TextWrapping.Wrap, Margin = new(0, i == 0 ? 4 : 8, 0, 0) }.Themed(TextBlock.ForegroundProperty, "Dim");
                WriteText(text, topic.Blocks[i].Text);
                WhatsNewTopics.Children.Add(text);
            }
        }
        WhatsNewScroll.ScrollToTop();
    }

    // What stands between ** is brighter than the text around it, as a setting's name is than its note
    private static void WriteText(TextBlock block, string text)
    {
        string[] parts = text.Split("**");
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] == "") continue;
            var run = new Run(parts[i]);
            if (i % 2 == 1) run.SetResourceReference(TextElement.ForegroundProperty, "Text");
            block.Inlines.Add(run);
        }
    }

    private void WhatsNewCloseClick(object sender, RoutedEventArgs e) => ShowWhatsNew(false);
    private void WhatsNewBackdropDown(object sender, MouseButtonEventArgs e) => ShowWhatsNew(false);
}
