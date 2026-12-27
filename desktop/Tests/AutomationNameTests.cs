using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Editor.Windows;

// A screen reader says what a person sees. A list's row with no name of its own is said by its type's name, or by a
// record's whole dump, so the automation tree of every place with lists is walked here.
internal static partial class Program
{
    static void CheckAutomationNames()
    {
        var dir = Directory.CreateTempSubdirectory("EditorNames-");
        var saved = AppSettings.Current;
        saved.Panels.Clear();
        (saved.RecentProjects, saved.StarredProjects, saved.HomeList, saved.LastProject) = ([], [], false, null);
        saved.Language = Loc.Instance.Language = "en";
        string project = Path.Combine(dir.FullName, "Names.jilo");
        using (var file = Editor.Core.Model.ProjectFile.Create(project,
            Editor.Core.Model.Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json"))))) { }
        (saved.RecentProjects, saved.StarredProjects) = ([project], [project]);

        var window = new EditorWindow(project) { ShowActivated = false, ShowInTaskbar = false, Left = -20000, Top = 0, Width = 1440, Height = 900, WindowStartupLocation = WindowStartupLocation.Manual };
        ShortcutsWindow? list = null;
        try
        {
            window.Show();
            T Part<T>(string name) => (T)window.FindName(name);
            void Settle()
            {
                window.UpdateLayout();
                var frame = new DispatcherFrame();
                window.HomeRead.ContinueWith(_ => window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => frame.Continue = false));
                Dispatcher.PushFrame(frame);
                window.UpdateLayout();
            }
            // Every name in a window's tree; the rows of the lists apart
            (List<string> All, List<string> Rows) Walk(Window of, string where)
            {
                var all = new List<string>();
                var rows = new List<string>();
                var bad = new List<string>();
                void Visit(AutomationPeer peer)
                {
                    string name = peer.GetName();
                    bool row = peer.GetAutomationControlType() is AutomationControlType.DataItem or AutomationControlType.ListItem;
                    // Said by the type of what the row holds. A word of the editor may be a type's name too ("Preset").
                    bool typed = peer is ItemAutomationPeer held && name == held.Item.GetType().Name;
                    if (name.Contains("Editor.Windows") || name.Contains("Editor.Core") || name.Contains("Editor.Canvas") ||
                        Regex.IsMatch(name, @"^\w+ \{ ") || typed)
                        bad.Add($"a {peer.GetClassName()} {peer.GetAutomationControlType()} \"{name}\"");
                    all.Add(name);
                    if (row) rows.Add(name);
                    peer.ResetChildrenCache();  // peers live on with their elements and keep the children of an earlier look
                    foreach (var child in peer.GetChildren() ?? []) Visit(child);
                }
                var root = UIElementAutomationPeer.CreatePeerForElement(of);
                Visit(root);
                Check(bad.Count == 0, $"names, {where}: {(bad.Count == 0 ? "no row is said by its type" : string.Join("; ", bad.Distinct()))}");
                return (all, rows);
            }
            (List<string> All, List<string> Rows) Look(string where)
            {
                Settle();
                return Walk(window, where);
            }
            void Has(List<string> rows, string where, params string[] names)
            {
                foreach (string name in names) Check(rows.Contains(name), $"names, {where}: a row called \"{name}\"{(rows.Contains(name) ? "" : $" ({string.Join(" | ", rows)})")}");
            }

            // Design: the lists of screens and layers, the tabs, the inspector's sections and rows
            var rows = Look("design").Rows;
            Has(rows, "design", "Names", "Home, start page", "Audio", "Volume", "Аудио");
            window.Session.Select("open-audio");
            rows = Look("design, one layer").Rows;
            Has(rows, "design, one layer", "Position", "Layout", "X, Y", "W, H");
            window.Session.ShowScreen("audio");
            window.Session.Select("open-volume");
            Look("design, another screen");

            // Logic: the code's values and the behaviour lines
            Part<RadioButton>("LogicMode").IsChecked = true;
            var logic = Look("logic");
            Check(window.InspectorPanel.BehaviorLines.Count > 0, "names: Logic has a behaviour line to say");
            Has(logic.Rows, "logic", window.InspectorPanel.BehaviorLines[0].Text);
            Check(logic.All.Count(name => name == window.InspectorPanel.BehaviorLines[0].Text) >= 2, "names: the behaviour line's button is named too");
            Part<RadioButton>("DesignMode").IsChecked = true;

            // The language is followed by rows that stay
            saved.Language = Loc.Instance.Language = "ru";
            Has(Look("Russian").Rows, "Russian", "Home, стартовая", window.InspectorPanel.Sections[0].Title);
            saved.Language = Loc.Instance.Language = "en";

            // Settings, each pane
            window.ShowSettings(true);
            foreach (string tab in new[] { "GeneralTab", "CanvasTab", "KeysTab", "AppIconTab" })
            {
                Part<RadioButton>(tab).IsChecked = true;
                rows = Look($"settings, {tab}").Rows;
                if (tab == "KeysTab") Has(rows, tab, window.KeyRows[0].Spoken);
                if (tab == "AppIconTab") Has(rows, tab, AppIcons.Options[0].Name);
            }
            window.ShowSettings(false);

            // The shortcuts window
            list = window.ShortcutsWindow();
            list.ShowActivated = false;
            list.Show();
            list.UpdateLayout();
            Has(Walk(list, "shortcuts").Rows, "shortcuts", list.Rows[0].Spoken);
            list.Close();
            list = null;

            // The command search: commands, screens and layers
            window.ShowPalette(true);
            Has(Look("command search").Rows, "command search", window.FoundCommands[0].Text);
            window.SearchCommand("Audio");
            Look("command search, places");
            window.ShowPalette(false);

            // The canvas tool's touch panels, on a new canvas beside the saved project
            window.NewCanvas();
            Has(Look("new canvas").Rows, "new canvas", window.Presets[0].Name, "Names", "Untitled");

            // The home page: the cards and the list, the starred, the panels to start with
            window.ShowWelcome();
            Has(Look("home, cards").Rows, "home", "Names");
            Part<RadioButton>("HomeAsList").IsChecked = true;
            Has(Look("home, list").Rows, "home, list", "Names");
            Part<RadioButton>("HomeExamples").IsChecked = true;
            Has(Look("home, examples").Rows, "home, examples", "Home", "Audio");
        }
        finally
        {
            list?.Close();
            saved.Language = Loc.Instance.Language = "en";
            window.Close();
            dir.Delete(true);
        }
    }
}
