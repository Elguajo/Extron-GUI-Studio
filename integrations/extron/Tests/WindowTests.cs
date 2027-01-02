using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Editor.Core.Agent;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;
using Editor.Windows;
using Extron.Studio;
using Extron.Studio.Export;

// What Extron GUI Studio adds to the editor's windows: IDs on the panels, touch panels, the export command and its card.
// What every edition has is checked on editions/Jilo (docs/development/TESTING.md).
internal static partial class Program
{
    static void CheckExtronWindows(Document home, string dir)
    {
        CheckExtronTexts();
        Check(ReleaseNotes.All.Count > 0, "what's new: the build of Studio has its release notes");
        CheckOwnNotes();
        CheckIds(home, dir);
        CheckWrongIds(home);
        CheckStudioRules(home);
        CheckTouchPanels(home, dir);
        CheckExportCard();
    }

    static void CheckExtronTexts()
    {
        var own = new ExtronIntegration().Texts;
        Check(own.Keys.All(key => Loc.Complete(key) && Loc.SameValues(key) && Loc.Instance[key] == own[key].En), $"texts: Studio's own {own.Count} come before the common ones, in both languages");
        Check(Edition.Current is { Name: "Extron GUI Studio", Executable: "Extron.Studio", DataFolder: "Extron GUI Studio" } && Loc.T("AboutCredit").Contains("Not affiliated with or endorsed by Extron") &&
            AppIcons.Options.Select(icon => icon.Name).SequenceEqual(["Outline", "Frost", "Indigo", "Ceramic", "Fluent"]) && AppIcons.Default == "Outline", "edition: the name, the settings folder and the five icons of the released Studio");
        Check(new[] { "en", "ru" }.All(language => { Loc.Instance.Language = language; return Loc.T("SaveFilter").Split('|') is { Length: 2 } save && save[1] == "*.sgdl" &&
            Loc.T("Filter").Split('|') is { Length: 2 } open && open[1].StartsWith("*.sgdl;*.json"); }), "sgdl: offered to save, with the earlier .studio.json to open");
        Loc.Instance.Language = "en";
        Check(EditorWindow.TargetName("Room", false) == "Room.sgdl" && EditorWindow.TargetName("Room.v2", false) == "Room.v2.sgdl" && EditorWindow.TargetName("Room.SGDL", false) == "Room.SGDL" && EditorWindow.TargetName("Room.gdl", false) == "Room.gdl.sgdl",
            "sgdl: the name in the save window gets its ending");
    }

    // 05-112, B2 to C4: what the shared core does by Studio's description of itself
    static void CheckStudioRules(Document home)
    {
        // The IDs: given by Studio's rules, which are in no project. A Control ID is a person's to set, an Object ID is not, an agent sets neither.
        const string control = "integrations.extron.ids.controlId", item = "integrations.extron.ids.objectId";
        Check(home.Snapshot()["integrations"] is null && home.WithProperty("mute", control, "9000").Snapshot()["layers"]!.AsArray().Single(layer => (string)layer!["key"]! == "mute")!.Id("controlId") == 9000, "rules: a Control ID is set by hand, no project holds the rules");
        Reject(() => home.WithProperty("mute", item, "9000"), "rules: an Object ID by hand");
        foreach (string id in new[] { control, item })
            Reject(() => EditorCommands.ApplyAll(home, new JsonArray(new JsonObject { ["op"] = "setProperty", ["layer"] = "mute", ["field"] = id, ["value"] = "9000" })), "rules: an agent sets no " + id);
        // As 0.5.0 saved a project: with the rules in it
        var saved = home.Snapshot();
        saved["integrations"] = JsonNode.Parse("""{"extron":{"numbers":{"controlId":["button","slider"],"objectId":["page","layer"]}}}""");
        var read = Document.Read(new JsonObject { ["schema"] = "jilo/4", ["document"] = saved }.ToJsonString());
        Check(read.Serialize() == home.Serialize() && NativeHomeExport.CreateFile(read, FixedId).AsSpan().SequenceEqual(NativeHomeExport.CreateFile(home, FixedId)), "rules: a project of 0.5.0 has the same IDs and gives the same GDL");

        // The Offline Page: in the menu, the bar's picture, the model's menu and the agent's operations as before
        var window = new EditorWindow(null);
        window.NewProject("tlp-pro-1025m");
        var offline = window.CommandOf("OfflinePage");
        Check(offline.Text == "Offline Page" && PanelItems.IconOf(ControlBar.CommandPrefix + "OfflinePage") == "IconSpecial" && window.PanelMenu().Items.Cast<MenuItem>().Select(entry => (string)entry.Header).SequenceEqual(["Make start page", "Enable Offline Page"]) &&
            offline.Run() && offline.On!() && window.Session.Screens[^1] is { Kind: ScreenKind.Special, Key: "offline", Name: "Offline Page" } && (string)window.PanelMenu().Items.Cast<MenuItem>().Last().Header == "Disable Offline Page", "Offline Page: Studio's menus have it");
        var project = window.Session.Document;
        var (after, _) = EditorCommands.ApplyAll(project, new JsonArray(new JsonObject { ["op"] = "setOfflinePage", ["enabled"] = false }));
        Check((bool)EditorCommands.Overview(project)["offlinePage"]! && !(bool)EditorCommands.Overview(after)["offlinePage"]! && EditorCommands.Describe(project, after).ToJsonString().Contains("Offline Page off."), "Offline Page: the agent switches it as before");
        Reject(() => after.AddPage("offline page"), "Offline Page: its name is kept");
        window.Close();
    }

    // 05-112: the problem list names an ID exactly when the export would refuse it
    static void CheckWrongIds(Document home)
    {
        Document With(string? layer, string id, int value)
        {
            var data = JsonNode.Parse(home.Serialize())!;
            var screen = data["document"]!["pages"] is JsonArray pages ? pages[0]! : data["document"]!;
            var element = layer is null ? screen["page"]! : screen["layers"]!.AsArray().Single(one => (string)one!["key"]! == layer)!;
            element["integrations"]!["extron"]!["ids"]![id] = value;
            return Document.Read(data.ToJsonString());
        }
        bool Exports(Document document)
        {
            try { return NativeHomeExport.CreateFile(document).Length > 0; }
            catch (NativeExportRefusedException) { return false; }
        }
        foreach (var (layer, id, value, wrong) in new (string?, string, int, int)[]
        {
            ("mute", "controlId", 0, 1), ("mute", "controlId", 65535, 0), ("mute", "controlId", 65536, 1), ("mute", "controlId", 8102, 2),
            ("mute", "objectId", -1, 1), ("mute", "objectId", 70000, 0), ("mute", "objectId", 104, 2), (null, "objectId", 65534, 0), (null, "objectId", 65535, 1), (null, "objectId", 103, 2)
        })
        {
            var document = With(layer, id, value);
            var found = document.WrongNumbers();
            Check(found.Count == wrong && Exports(document) == (wrong == 0) && found.All(one => one.Label == (id == "controlId" ? "Control ID" : "Object ID") && one.Value == $"{value}"),
                $"IDs: {layer ?? "page"} with {id} {value} is {(wrong == 0 ? "fine" : "named")}, and the export agrees");
        }
    }

    static void CheckIds(Document home, string dir)
    {
        var saved = AppSettings.Current;
        saved.Panels.Clear();
        saved.ControlBar.Clear();
        saved.ControlBarHidden = false;
        saved.Language = Loc.Instance.Language = "en";
        string path = System.IO.Path.Combine(dir, "Ids.studio.json");
        File.WriteAllText(path, StudioHome());
        var window = new EditorWindow(path) { ShowActivated = false, ShowInTaskbar = false, Width = 1600, Height = 860 };
        window.Show();
        try
        {
            var w = window.Session;
            void Settle() { window.UpdateLayout(); window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); }
            static IEnumerable<T> Inside<T>(DependencyObject at) where T : DependencyObject => LogicalTreeHelper.GetChildren(at).OfType<DependencyObject>()
                .SelectMany(child => Inside<T>(child).Concat(child is T found ? [found] : []));
            string Shown() => string.Join(" ", window.ControlPanel.BarNow);
            Button Named(string item, string tip) => Inside<Button>(window.ControlPanel.BarContent(item)).First(button => ((string)button.ToolTip).StartsWith(tip, StringComparison.Ordinal));
            const string control = "integrations.extron.ids.controlId";

            // 05-145: the Control ID in the list of layers, while Settings say so
            string Listed() { Settle(); return string.Join(" ", ((ItemsControl)window.FindName("LayerRows")).Items.Cast<SideRow>().Select(row => $"{row.Key}:{row.Note}")); }
            var numbers = (ToggleButton)window.FindName("NumbersSwitch");
            string listed = Listed();
            window.CommandOf("SettingsCommand").Run();
            bool offered = ((FrameworkElement)window.FindName("NumbersRow")).Visibility == Visibility.Visible && numbers.IsChecked == true;
            numbers.IsChecked = false;
            string without = Listed();
            numbers.IsChecked = true;
            window.ShowSettings(false);
            Check(listed == "volume:8102 mute:8101 title: card:" && offered && without == "volume: mute: title: card:" && Listed() == listed, $"layer list: the Control IDs of a button and a slider, switched off and on in Settings ({listed} | {without})");
            w.EditProperty("mute", control, "8200");
            Check(Listed().Contains("mute:8200") && w.Undo() && Listed() == listed, "layer list: a Control ID typed anew is there at once, and so is its undo");

            // Design: the Control ID alone, a field; the Object ID once the user puts its section there
            w.Select("mute");
            Settle();
            Check(window.InspectorPanel.Sections.Select(section => section.Title).SequenceEqual(["Position", "Layout", "States", "Text", "ID"]), "right card: a button's sections end with its ID");
            Check(window.InspectorPanel.Sections.Single(s => s.Key == "Ids").Rows is [FieldPair { LeftKey: "Control ID", LeftValue: "8101", LeftProperty: control, RightKey: null, Wide: true } only] && only.LeftTip!.Contains("GUI Designer") &&
                !window.InspectorPanel.Sections.SelectMany(s => s.Rows).OfType<FieldPair>().Any(pair => pair.LeftValue == "103" || pair.RightValue == "103"), "right card: Design shows the Control ID alone, the Object ID is not there");
            window.CommandOf("CustomizeSections").Run();
            window.PlaceSection("ObjectId", 0);
            window.CommandOf("CustomizeSections").Run();
            Settle();
            Check(window.InspectorPanel.Sections[0] is { Key: "ObjectId", Title: "Object ID" } first && first.Rows is [FieldPair { LeftValue: "103", LeftProperty: null, LeftName: "Object ID" } its] && its.LeftTip!.Contains("cannot be changed"),
                "right card: the Object ID stands where the user put it, only to read");
            w.Select(null);
            Settle();
            Check(window.InspectorPanel.Sections[0].Rows is [FieldPair { LeftValue: "100" }], "right card: the screen has its Object ID too");
            saved.SectionOrder.Clear();

            // The Control Panel
            w.Select("mute");
            window.CommandOf("CustomizeBar").Run();
            window.PlaceOnBar("id", 12);
            window.CommandOf("CustomizeBar").Run();
            Settle();
            var field = Inside<TextBox>(window.ControlPanel.BarContent("id")).Single();
            Check(Shown().Split(' ').Contains("id") && field.Text == "8101" && Equals(field.Tag, control), "control panel: the Control ID is a field the user may add");
            field.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, null, field) { RoutedEvent = Keyboard.GotKeyboardFocusEvent });
            field.Text = "8200";
            field.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, field, null) { RoutedEvent = Keyboard.LostKeyboardFocusEvent });
            Settle();
            Check(w.Layer("mute")!.Data.Id("controlId") == 8200 && w.Undo() && w.Layer("mute")!.Data.Id("controlId") == 8101, "control panel: typed there, it is changed in one step");
            saved.ControlBar.Clear();
            window.CommandOf("LogicCommand").Run();
            Settle();
            Check(Shown() == "behavior connect ids" && Named("ids", "Copy Control ID").Content is "Control ID 8101" && Named("ids", "Copy Object ID").Content is "Object ID 103", "control panel: Logic keeps its own set");

            // Logic shows Code as Dev Mode: the IDs a program needs first
            var values = window.InspectorPanel.CodeValues.SelectMany(section => section.Rows).OfType<ValueRow>().ToList();
            Check(window.InspectorPanel.CodeShown && values is [{ Key: "Control ID", Value: "8101" }, { Key: "Object ID", Value: "103", Tip.Length: > 0 }, { Key: "key" }, ..] && window.InspectorPanel.Code.Contains("\"controlId\": 8101"),
                "code: Control ID 8101 first, then Object ID 103 and the record itself");
            window.CommandOf("DesignCommand").Run();

            w.Select(null);
            window.ShowPalette(true);
            window.SearchCommand("8101");
            Check(window.FoundCommands is [{ Keys: "ID 8101" } found, ..] && found.Path.EndsWith("Home") && window.PaletteKey(Key.Enter, ModifierKeys.None) && w.Selection == "mute", "search: a Control ID leads to its control");

            // The menu
            var menu = window.MainMenu.Entries();
            var export = window.CommandOf("ExportCommand");
            Check(menu[0] is Command { Id: "FindCommand" } && menu[1] is null && menu[2] == export && menu[3] is null && menu[4] is CommandMenu { Id: "FileMenu" } && export is { Can: true, Text: "Export GDL…", Keys: "Ctrl+Alt+E", Icon: "IconExport" },
                "menu: its order, the search first, then Export with its picture and key");
            var (ready, text) = ExportWindow.Check(w.Document.HideLayers(["mute"], true));
            Check(ready && text.Contains(Loc.Format("NativeHidden", "Mute")) && !ExportWindow.Check(w.Document).Text.Contains(Loc.Format("NativeHidden", "Mute")), "hidden: the export says which layers the panel will show");

            // An earlier project is saved in place and stays Studio's
            string before = File.ReadAllText(path);
            w.Nudge(1, 0);
            window.SaveProject();
            var again = Document.Read(File.ReadAllText(path));
            Check(File.ReadAllText(path) != before && window.Project!.File!.Path == path && again.Preset == "tlp-pro-1025m" && Ids(again).SequenceEqual(Ids(home)), "sgdl: a .studio.json project is saved in place with its panel and numbers");
        }
        finally
        {
            window.SaveProject();  // or closing asks about the changes
            saved.ControlBar.Clear();
            saved.SectionOrder.Clear();
            window.Close();
        }

        // 05-001: Export needs no ExporterKit; without the kit only the kit's comparison path is refused
        var kitSetting = Environment.GetEnvironmentVariable(ExporterKit.Variable);
        Environment.SetEnvironmentVariable(ExporterKit.Variable, System.IO.Path.Combine(System.IO.Path.GetTempPath(), "no-exporter-kit"));
        try
        {
            var bare = new EditorWindow();
            Check(bare.CommandOf("ExportCommand").Can, "Export available without ExporterKit");
            bare.Close();
            string target = System.IO.Path.Combine(dir, "no-kit.exui");
            try { StudioExporter.ExportExui(home, target); throw new Exception("EXUI export ran without the kit"); }
            catch (ExporterUnavailableException ex) { Check(!File.Exists(target), $"EXUI export without the kit refused ({ex.Message})"); }
        }
        finally { Environment.SetEnvironmentVariable(ExporterKit.Variable, kitSetting); }
    }

    static void CheckTouchPanels(Document home, string dir)
    {
        var window = new EditorWindow(null);
        Check(window.HomePanelMenu().Items.Cast<MenuItem>().Select(item => (string)item.Header).SequenceEqual(["All panels", "TLP Pro 1025M", "TLP Pro 300M", "Own size"]) && !window.CommandOf("ExportCommand").Can,
            "home page: offers the touch panels alone; nothing to export there");
        window.NewProject("tlp-pro-300m-portrait");
        Check(window.Session.Size == new CanvasSize(320, 480) && window.Session.Document.Preset == "tlp-pro-300m-portrait" && ((TextBlock)window.FindName("StatusPanel")).Text == "TLP Pro 300M · 320 × 480", "a new project for a touch panel");
        Check(window.CommandOf("ExportCommand").Can && ExportWindow.Check(window.Session.Document) is (false, var other) && other.Contains("Only TLP Pro 1025M"), "export: the other panel is refused with the reason");
        window.Close();

        var drawn = new EditorWindow(null);
        drawn.Session.ChooseCanvas(new(600, 400), "Drawn");
        Check(ExportWindow.Check(drawn.Session.Document) is (false, var refused) && refused.Contains("Choose a touch panel first"), "own size: no GDL without a touch panel, with the reason");
        drawn.TakePreset("tlp-pro-1025m");
        Check(drawn.Session.Document.Preset == "tlp-pro-1025m" && drawn.Session.Undo() && drawn.Session.Size.Width == 600, "own size: a panel chosen takes the pages over, one step back");
        while (drawn.Session.Undo()) { }
        drawn.Close();

        // Made here or in another edition, a project has the numbers GUI Designer needs
        var made = Document.Create("tlp-pro-1025m", "Room").AddLayer("page-1", "button", new(0, 0, 200, 80)).Document;
        var neutral = ProjectSetup.Current;
        string foreign;
        ProjectSetup.Current = new();
        try { foreign = Document.Create(new CanvasSize(1280, 800), "Room").AddLayer("page-1", "button", new(0, 0, 200, 80)).Document.Serialize(); }
        finally { ProjectSetup.Current = neutral; }
        Check(NativeHomeExport.CreateFile(made).Length > 0 && !foreign.Contains("objectId") && NativeHomeExport.CreateFile(Document.Read(foreign).WithPreset("tlp-pro-1025m")).Length > 0,
            "export: a project begun in Jilo gets its numbers here and is exported");
    }

    // 05-078: the export window is a card as the editor's others. It had colours, sizes and system buttons of its own.
    static void CheckExportCard()
    {
        AppSettings.Current.Panels.Clear();
        var window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false, Width = 960, Height = 600 };
        window.Show();
        var root = (Grid)window.Content;
        int children = root.Children.Count;

        // Opens the export window by its command and looks at it from inside ShowDialog
        void Export(Action<ExportWindow> look)
        {
            bool shown = false;
            window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
            {
                var export = Application.Current.Windows.OfType<ExportWindow>().Single();
                try { shown = true; export.UpdateLayout(); look(export); }
                finally { if (export.IsVisible) export.Close(); }
            });
            window.CommandOf("ExportCommand").Run();
            Check(shown, "cards: the command shows the export window");
        }
        static IEnumerable<DependencyObject> All(DependencyObject at) => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(at))
            .Select(i => VisualTreeHelper.GetChild(at, i)).SelectMany(child => All(child).Prepend(child));
        // What is painted in a colour that the theme does not have
        static string Foreign(Window card)
        {
            var theme = Application.Current.Resources.MergedDictionaries.SelectMany(all => all.Values.OfType<SolidColorBrush>()).Select(brush => brush.Color).ToHashSet();
            // Only what is drawn: a control hands its brushes to its template, and a border of no thickness has no line
            static IEnumerable<(string What, Brush? Brush)> Drawn(DependencyObject at) => at switch
            {
                Border border => [("Background", border.Background), ("BorderBrush", border.BorderThickness == default ? null : border.BorderBrush)],
                Panel panel => [("Background", panel.Background)],
                Shape shape => [("Fill", shape.Fill), ("Stroke", shape.Stroke)],
                TextBlock text => [("Foreground", text.Foreground)],
                TextBox box => [("Foreground", box.Foreground), ("CaretBrush", box.CaretBrush), ("SelectionBrush", box.SelectionBrush)],
                _ => []
            };
            return string.Join("; ", (from at in All(card).OfType<FrameworkElement>()
                where at.IsVisible && at.ActualWidth > 0 && at.ActualHeight > 0 && at.TemplatedParent is not ProgressBar
                from drawn in Drawn(at)
                where drawn.Brush is SolidColorBrush { Color: { A: > 0 } color } && !theme.Contains(color)
                select $"{at.GetType().Name} {at.Name} {drawn.What} {drawn.Brush}").Distinct().Take(5));
        }
        try
        {
            foreach (string theme in Theme.Names)
            {
                Theme.Apply(theme);
                Export(export =>
                {
                    string foreign = Foreign(export);
                    Check(foreign == "", $"cards: the export window has only the colours of the {theme} theme {foreign}");
                    var dialog = new Dialog(window, "Title", "Text", "Do", "Other", "Cancel") { ShowActivated = false };
                    dialog.Show();
                    dialog.UpdateLayout();
                    foreign = Foreign(dialog);
                    var (mine, its) = ((Border)export.Content, (Border)dialog.Content);
                    var (main, primary) = ((Button)export.FindName("NativeGdl"), (Button)dialog.FindName("PrimaryButton"));
                    Check(foreign == "" && mine.CornerRadius == its.CornerRadius && Equals(mine.Background, its.Background) && Equals(mine.BorderBrush, its.BorderBrush) &&
                        main.ActualHeight == primary.ActualHeight && Equals(main.Background, primary.Background) && Equals(main.Foreground, primary.Foreground),
                        $"cards: the export window is the same card with the same main button as a question, {theme} {foreign}");
                    dialog.Close();
                });
            }
            Export(export =>
            {
                Check(root.Children.Count == children + 1 && export.Owner == window, "cards: the editor is dimmed under the export window");
                Check(export.ActualHeight <= window.ActualHeight + 80 && ((FrameworkElement)export.FindName("NativeGdl")).IsVisible,
                    $"cards: the export window is no higher than the smallest editor ({export.ActualHeight - 80:0} of {window.ActualHeight:0})");
                double field = ((FrameworkElement)((TextBox)export.FindName("SourcePath")).Parent).ActualHeight;
                double button = All((Button)export.FindName("SavePackage")).OfType<Border>().Single(border => border.Name == "B").ActualHeight;
                Check(field == 28 && button == 28, $"cards: a field and the button beside it are 28 high ({field}, {button})");
                var source = (TextBox)export.FindName("SourcePath");
                // The button's own value: without ExporterKit its whole section is off, as on GitHub
                bool Takes(string file) { source.Text = file; return Equals(((Button)export.FindName("SavePackage")).ReadLocalValue(UIElement.IsEnabledProperty), true); }
                Check(!Takes("Older.gdl") && Takes("Room.sgdl") && Takes("Room.studio.json"), "sgdl: the export window takes it as a source");
                Check(All(export).OfType<Button>().Where(one => one.IsVisible && one.Content is not string).All(one => AutomationProperties.GetName(one) != ""), "cards: a button with a picture says its name");
                export.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(export)!, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                Check(!export.IsVisible, "cards: Esc closes the export window");
            });
            Check(root.Children.Count == children, "cards: and the editor is bright again");

            // At another monitor's scale
            var card = new ExportWindow { ShowActivated = false, ShowInTaskbar = false };
            card.Show();
            ChangeDpi(card, 240);
            var screen = WorkArea(card);
            Check(card.MinWidth * 2.5 <= screen.Width && card.MinHeight * 2.5 <= screen.Height, "DPI: the export window can be made to fit the screen at 250 %");
            card.Close();
        }
        finally
        {
            Theme.Apply(Theme.Default);
            window.Close();
        }
    }
}
