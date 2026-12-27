using System.IO;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
using Extron.Studio.Export;
using Extron.Studio.Windows;
using SkiaSharp;

// 04-003: the editor's canvas over Home. Input → expected result as written in docs/history/04-003-home-canvas.md.
internal static partial class Program
{
    static void CheckEditor(StudioDocument home)
    {
        // Settings of this run go to a temporary file, never to the user's profile
        var settingsDir = Directory.CreateTempSubdirectory("StudioSettings-");
        string settingsPath = Path.Combine(settingsDir.FullName, "settings.json");
        Environment.SetEnvironmentVariable("EXTRON_STUDIO_SETTINGS", settingsPath);
        var fresh = AppSettings.Load(settingsPath);
        Check(fresh.Language == "en" && fresh.DottedGrid && fresh.HoverOutline && !fresh.ReopenLast && fresh.AppIcon == "Outline",
            "settings default to English, dotted grid and hover outline on");
        new AppSettings { Language = "ru", DottedGrid = false, ReopenLast = true, LastProject = "C:\\x.json", AppIcon = "Frost" }.Save(settingsPath);
        var kept = AppSettings.Load(settingsPath);
        Check(kept.Language == "ru" && !kept.DottedGrid && kept.ReopenLast && kept.LastProject == "C:\\x.json" &&
            kept.AppIcon == "Frost" && !File.Exists(settingsPath + ".tmp"), "settings survive a restart");
        File.WriteAllText(settingsPath, "{\"Language\":\"ru\"}");
        Check(AppSettings.Load(settingsPath).AppIcon == "Outline", "old settings get the default app icon");
        File.WriteAllText(settingsPath, "{\"AppIcon\":\"unknown\"}");
        Check(AppSettings.Load(settingsPath).AppIcon == "Outline", "unknown icon preference falls back to Outline");
        File.WriteAllText(settingsPath, "{ broken");
        Check(AppSettings.Load(settingsPath).Language == "en", "a broken settings file gives the defaults");
        File.Delete(settingsPath);

        string before = home.Serialize();
        var session = new EditorSession(home);
        Check(session.Screens.Count == 1 && string.Join(",", session.Screens[0].Layers.Select(l => l.Key)) == "card,title,mute,volume",
            "editor reads Home: one page, four layers in order");
        var page = session.Screens[0];
        Check(EditorSession.HitTest(page, 150, 250) == "mute" && EditorSession.HitTest(page, 100, 100) == "card" &&
            EditorSession.HitTest(page, 10, 10) == null, "click picks the front layer under the point, empty field none");

        // Design: Home drawn at panel scale, the layers where their rect says
        using (var bitmap = Render(session, EditorMode.Design))
        {
            Check(Near(bitmap.GetPixel(10, 10), "#122036") && Near(bitmap.GetPixel(100, 300), "#1D2D45") &&
                Near(bitmap.GetPixel(120, 280), "#284266"), "canvas draws page background, Card and Mute at their places");
        }
        using (var plain = Render(session, EditorMode.Design, camera: new Camera(0.25, 900, 600)))
        using (var dotted = Render(session, EditorMode.Design, camera: new Camera(0.25, 900, 600), dots: true))
            Check(Near(plain.GetPixel(9, 9), "#131416") && dotted.GetPixel(9, 9).Red > plain.GetPixel(9, 9).Red + 3,
                "dotted grid draws PopkaStudio's dots on the field");

        // 04-005: a screen is recorded once and replayed; what Try changes in it must still show.
        {
            var trial = new EditorSession(home);
            SKColor Mute() { using var b = Render(trial, EditorMode.Design); return b.GetPixel(120, 280); }
            var normal = Mute();
            trial.StartTry();
            trial.TryPress(120, 280);
            var pressed = Mute();
            trial.TryRelease();
            var released = Mute();
            Check(pressed != normal && released == normal, "recorded screen follows Try: Mute pressed and released");
        }

        // 04-005: frame time of the canvas at 1920 × 1200 with the dotted grid, as the window pans (not a pass/fail check)
        {
            var timing = new EditorSession(home);
            var info = new SKImageInfo(1920, 1200, SKColorType.Bgra8888, SKAlphaType.Premul);
            using var surface = SKSurface.Create(info);
            var camera = SceneLayout.Fit(timing, 1920, 1200, new Insets(280, 62, 300, 52));
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 100; i++)
                CanvasRenderer.Draw(surface.Canvas, timing, camera with { X = camera.X + i % 40 }, i % 2 == 0 ? "mute" : null, dots: true);
            Console.WriteLine($"MEASURE canvas 1920 × 1200 with dots: {watch.Elapsed.TotalMilliseconds / 100:F2} ms per frame");
        }
        session.Select("mute");
        using (var bitmap = Render(session, EditorMode.Design))
        {
            var frame = bitmap.GetPixel(112, 250);
            Check(frame.Blue > 200 && frame.Blue > frame.Red + 100, "selected Mute gets the accent frame");
        }

        session.SetMode(EditorMode.Logic);
        Check(session.Mode == EditorMode.Logic && session.Selection == "mute", "Design → Logic keeps the selected layer");
        session.StartTry();
        session.TryPress(150, 250);
        Check(session.Trying && session.TryPage == "home" && session.Pressed == "mute", "Try from Logic: Mute pressed under the finger");
        using (var bitmap = Render(session, EditorMode.Logic))
            Check(Near(bitmap.GetPixel(120, 280), "#3B5780"), "pressed Mute drawn in its Pressed state");
        session.TryRelease();
        session.TryPress(330 + 440 * 0.25, 250);
        session.TryRelease();
        Check(Math.Abs(session.SliderValue("volume") - 0.25) < 0.01, "Try moves Volume to the touched value");
        session.StopTry();
        Check(!session.Trying && session.Mode == EditorMode.Logic && session.Selection == "mute" && home.Serialize() == before,
            "leaving Try returns to Logic with Mute selected, document unchanged");

        // A project with links: Try runs them; Logic draws the arrows
        var audio = StudioDocument.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json")));
        string original = audio.Serialize();
        var flow = new EditorSession(audio);
        Check(string.Join(",", flow.BehaviorOf("open-audio").Select(EditorWindow.Describe)) == "Press → Audio" &&
            string.Join(",", flow.BehaviorOf("close-volume").Select(EditorWindow.Describe)) == "Release → hide Volume",
            "Design shows the button's behavior line in English by default");
        Loc.Instance.Language = "ru";
        Check(EditorWindow.Describe(flow.BehaviorOf("close-volume")[0]) == "Release → скрыть Volume" && Loc.T("Open") == "Открыть…",
            "Russian switches without a restart");
        Loc.Instance.Language = "en";
        Check(Loc.Keys.All(Loc.Complete), "every interface text has English and Russian");
        Check(!Loc.Repeated.Any(), $"every interface text is given in one file ({string.Join(", ", Loc.Repeated)})");
        var uneven = Loc.Keys.Where(key => !Loc.SameValues(key)).ToList();
        Check(uneven.Count == 0 && Loc.SameValues("{0} of {1:N0}", "{1} {0}") && !Loc.SameValues("{0} of {1}", "{0}") && !Loc.SameValues("{0}", "{1}"),
            $"both languages of a text take the same values ({string.Join(", ", uneven)})");
        flow.StartTry();
        flow.TryPress(150, 250);
        flow.TryRelease();
        Check(flow.TryPage == "audio", "Try: Press on Audio opens the Audio page");
        flow.TryPress(150, 250);
        Check(flow.TryPopup == "volume", "Try: Press on Volume shows the popup");
        flow.TryRelease();
        flow.TryPress(30, 30);
        Check(flow.TryPopup == "volume", "Try: Close acts on Release, not Press");
        flow.TryRelease();
        Check(flow.TryPopup is null && audio.Serialize() == original, "Try: Release on Close hides the popup, document unchanged");
        flow.StopTry();

        // Stopping Try while Close is still held resets pressed state, popup and restores editor selection.
        flow.Select("open-audio");
        flow.StartTry();
        flow.TryPress(150, 250);
        flow.TryRelease();
        flow.TryPress(150, 250);
        flow.TryRelease();
        flow.TryPress(30, 30);
        Check(flow.TryPage == "audio" && flow.TryPopup == "volume" && flow.Pressed == "close-volume",
            "Try: holding Close keeps Volume popup visible");
        flow.StopTry();
        Check(!flow.Trying && flow.Pressed is null && flow.TryPopup is null && flow.Selection == "open-audio" && audio.Serialize() == original,
            "stopping Try while Close is pressed clears preview state and restores selection");
        flow.StartTry();
        Check(flow.Trying && flow.TryPage == "home" && flow.TryPopup is null && flow.Pressed is null && audio.Serialize() == original,
            "fresh Try starts clean on Home without stale pressed key or popup");
        flow.StopTry();
        flow.ShowScreen("audio");
        flow.StartTry();
        Check(flow.TryPage == "audio", "Try starts on the page shown in Design");
        flow.StopTry();
        flow.SetMode(EditorMode.Logic);
        Check(SceneLayout.Place(flow).Count == 3, "Logic places every page and popup");
        using (var bitmap = Render(flow, EditorMode.Logic, 1600, 500))
        {
            int accent = 0;
            for (int y = 0; y < bitmap.Height; y++)
                for (int x = 0; x < bitmap.Width; x++)
                    if (Near(bitmap.GetPixel(x, y), "#4C8DFF", 40)) accent++;
            Check(accent > 100, $"Logic draws the links ({accent} accent pixels)");
        }

        var window = new EditorWindow();
        Check(window.Session.Screens.Count == 1 && window.Session.Mode == EditorMode.Design && Loc.Instance.Language == "en",
            "editor window opens Home in Design, in English");

        Check(window.CommandOf("ExportCommand").Can, "Export available");
        // 05-001: Export no longer needs ExporterKit; without the kit only the kit's comparison path is refused
        var kitSetting = Environment.GetEnvironmentVariable(ExporterKit.Variable);
        Environment.SetEnvironmentVariable(ExporterKit.Variable, Path.Combine(Path.GetTempPath(), "no-exporter-kit"));
        try
        {
            var bare = new EditorWindow();
            Check(bare.CommandOf("ExportCommand").Can, "Export available without ExporterKit");
            bare.Close();
            string target = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.exui");
            try { StudioExporter.ExportExui(home, target); throw new Exception("EXUI export ran without the kit"); }
            catch (ExporterUnavailableException ex) { Check(!File.Exists(target), $"EXUI export without the kit refused ({ex.Message})"); }
        }
        finally { Environment.SetEnvironmentVariable(ExporterKit.Variable, kitSetting); }

        // 04-005: the canvas draws on the GPU where the driver allows; otherwise on the CPU, saying why
        var canvasSurface = (SkiaSurface)window.FindName("Surface");
        Environment.SetEnvironmentVariable("EXTRON_STUDIO_CANVAS", "cpu");
        var forced = new SkiaSurface();
        Environment.SetEnvironmentVariable("EXTRON_STUDIO_CANVAS", null);
        Check((canvasSurface.Backend == "gpu" || !string.IsNullOrEmpty(canvasSurface.FallbackReason)) &&
            forced.Backend == "cpu" && forced.FallbackReason == "EXTRON_STUDIO_CANVAS=cpu",
            $"canvas backend: {canvasSurface.Backend}{(canvasSurface.FallbackReason is { } why ? $" ({why})" : "")}; EXTRON_STUDIO_CANVAS=cpu forces the CPU");
        // Nothing selected: the screen and the project, as Figma's panel shows the page; in Try the head alone
        string? screenLine = window.InspectorPanel.Line;
        var screenTitles = window.InspectorPanel.Sections.Select(s => s.Title).ToList();
        window.Session.Select("mute");
        string? line = window.InspectorPanel.Line;
        window.Session.StartTry();
        bool bareInTry = window.InspectorPanel.Line is null;
        window.Session.StopTry();
        Check(screenLine == "Home | Page · start page" && screenTitles.SequenceEqual(["Background", "Panel", "Project"]) &&
            line == $"Mute | Button · {window.Session.Screen(window.Session.ActiveScreen).Name}" && bareInTry,
            $"right card: the screen with nothing selected ({string.Join(", ", screenTitles)}), name and kind for a layer, the head alone in Try");

        // Properties as Figma's Design panel: sections for the kind; a button's three states as fill and text colour
        window.Session.Select("mute");
        var titles = window.InspectorPanel.Sections.Select(s => s.Title).ToList();
        var states = window.InspectorPanel.Sections.FirstOrDefault(s => s.Title == "States")?.Rows.OfType<ColorRow>().ToList() ?? [];
        Check(titles.SequenceEqual(["Position", "Layout", "States", "Text", "ID"]) && states.Count == 3 &&
            states[0].Label == "Normal" && states[1].First.Hex == "9E223D" && states[0].Second?.Hex == "F7FAFF",
            $"properties of Mute: {string.Join(", ", titles)}; three states with fill and text colour");
        window.Session.Select("card");
        var shapeTitles = window.InspectorPanel.Sections.Select(s => s.Title).ToList();
        Check(shapeTitles.SequenceEqual(["Position", "Layout", "Appearance", "Fill"]),
            $"properties of a shape without a stroke: {string.Join(", ", shapeTitles)}");
        // 05-079: one number in Design, the one a program works with, and it says what it is
        window.Session.Select("mute");
        Check(window.InspectorPanel.Sections.Single(s => s.Key == "Ids").Rows is [FieldPair { LeftKey: "Control ID", LeftValue: "8101", LeftProperty: "controlId", RightKey: null, Wide: true } only] && only.LeftTip!.Contains("GUI Designer") &&
            !window.InspectorPanel.Sections.SelectMany(s => s.Rows).OfType<FieldPair>().Any(pair => pair.LeftValue == "103" || pair.RightValue == "103"), "Design shows the Control ID alone, the Object ID is not there");
        // Logic shows Code as Dev Mode: the IDs a program needs, the colours and the record itself; Design the properties
        window.Session.Select("mute");
        bool propertiesInDesign = !window.InspectorPanel.CodeShown;

        // 05-005: the visible WPF field templates must be reused and display the newly selected record.
        var propHost = (System.Windows.Controls.StackPanel)window.InspectorPanel.FindName("PropSections");
        void LayoutInspector()
        {
            var size = new System.Windows.Size(window.Width, window.Height);
            var content = (System.Windows.FrameworkElement)window.Content;
            content.Measure(size);
            content.Arrange(new System.Windows.Rect(size));
            content.UpdateLayout();
            window.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(() => { }));
        }
        System.Windows.Controls.ItemsControl ActiveView(System.Windows.Controls.StackPanel host) =>
            host.Children.OfType<System.Windows.Controls.ItemsControl>().Single(view => view.Visibility == System.Windows.Visibility.Visible);
        IEnumerable<T> Descendants<T>(System.Windows.DependencyObject root) where T : System.Windows.DependencyObject
        {
            for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
                if (child is T found) yield return found;
                foreach (var nested in Descendants<T>(child)) yield return nested;
            }
        }
        System.Windows.Controls.TextBox Field(string tag) => Descendants<System.Windows.Controls.TextBox>(ActiveView(propHost))
            .Single(field => Equals(field.Tag, tag));
        LayoutInspector();
        var muteView = ActiveView(propHost);
        var widthField = Field("W");
        Check(widthField.Text == "172" && Field("states.normal.fill").Text == "284266", "visible Mute fields show the selected geometry and colour");
        window.Session.Select("card");
        LayoutInspector();
        Check(Field("W").Text == "800", "visible shape fields show the newly selected Card");
        window.Session.Select("mute");
        LayoutInspector();
        Check(ReferenceEquals(muteView, ActiveView(propHost)) && ReferenceEquals(widthField, Field("W")) && widthField.Text == "172",
            "switching back to Mute reuses its actual WPF field controls");
        window.Session.EditProperty("mute", "W", "190");
        LayoutInspector();
        Check(ReferenceEquals(widthField, Field("W")) && widthField.Text == "190" && window.Session.Undo(),
            "the reused width field updates on property edits and supports undo");

        window.Session.SetMode(EditorMode.Logic);
        var values = window.InspectorPanel.CodeValues.SelectMany(s => s.Rows).OfType<ValueRow>().ToList();
        Check(propertiesInDesign && window.InspectorPanel.CodeShown && window.Session.Selection == "mute" && values is [{ Key: "Control ID", Value: "8101" }, { Key: "Object ID", Value: "103", Tip.Length: > 0 }, { Key: "key" }, ..] && values.Any(v => v.Value == "#9E223D") &&
            window.InspectorPanel.Code.Contains("\"controlId\": 8101") && window.InspectorPanel.Code.Contains("[112, 218, 172, 66]"),
            "Logic shows code: Control ID 8101 first, then Object ID 103, the feedback fill and the record with its rect on one line; Design shows properties");
        LayoutInspector();
        var codeView = (CodePreview)window.InspectorPanel.FindName("CodeText");
        var codeHost = (System.Windows.Controls.StackPanel)window.InspectorPanel.FindName("CodeSections");
        var codePeer = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(codeView);
        Check(codeView.Text == window.InspectorPanel.Code && Descendants<System.Windows.Controls.Button>(ActiveView(codeHost))
            .Any(button => button.DataContext is ValueRow row && row.Key == "Control ID" && row.Value == "8101") &&
            codePeer?.GetName() == window.InspectorPanel.Code,
            "the visible formatted JSON and copy buttons use the selected layer's values");
        window.Session.Select("volume");
        LayoutInspector();
        Check(codeView.Text == window.InspectorPanel.Code && codeView.Text.Contains("\"controlId\": 8102") &&
            Descendants<System.Windows.Controls.Button>(ActiveView(codeHost)).Any(button => button.DataContext is ValueRow row && row.Value == "8102"),
            "the Logic preview and copy rows follow a different selection");
        window.Session.Select("mute");
        window.Session.SetMode(EditorMode.Design);

        window.Session.StartTry();
        var hiddenInspector = window.InspectorPanel.Sections;
        var hiddenCode = window.InspectorPanel.CodeValues;
        window.Session.TryPress(440, 250);
        window.Session.TryMove(660, 250);
        Check(ReferenceEquals(hiddenInspector, window.InspectorPanel.Sections) && ReferenceEquals(hiddenCode, window.InspectorPanel.CodeValues) &&
            window.Session.SliderValue("volume") > 0.5 && window.InspectorPanel.Line is null,
            "Try slider updates the live state without rebuilding the hidden inspector");
        window.Session.TryRelease();
        window.Session.StopTry();
        Check(window.InspectorPanel.Line?.StartsWith("Mute |") == true, "stopping Try restores the selected inspector");

        // 04-006: the bottom bar as Figma's — Move by default, H and V choose, Space holds Hand; its tools follow the
        // mode; hidden in Try, back with the same tool after it
        string toolFirst = window.ActiveTool, designTools = window.ModeTools;
        window.ToolKey(System.Windows.Input.Key.H, down: true);
        string afterH = window.ActiveTool;
        window.ToolKey(System.Windows.Input.Key.V, down: true);
        window.ToolKey(System.Windows.Input.Key.Space, down: true);
        string spaceHeld = window.ActiveTool;
        window.ToolKey(System.Windows.Input.Key.Space, down: true, repeat: true);
        window.ToolKey(System.Windows.Input.Key.Space, down: false);
        string spaceUp = window.ActiveTool;
        window.Session.SetMode(EditorMode.Logic);
        string logicTools = window.ModeTools;
        window.ToolKey(System.Windows.Input.Key.H, down: true);
        window.Session.StartTry();
        bool hiddenInTry = !window.ToolBarShown && window.ActiveTool == "Move" && !window.ToolKey(System.Windows.Input.Key.V, down: true);
        window.Session.StopTry();
        Check(toolFirst == "Move" && designTools == "Design" && afterH == "Hand" && spaceHeld == "Hand" && spaceUp == "Move" &&
            logicTools == "Logic" && hiddenInTry && window.ToolBarShown && window.ActiveTool == "Hand" && window.Session.Selection == "mute",
            $"bottom bar: {toolFirst} first, H → {afterH}, Space held → {spaceHeld}, released → {spaceUp}; tools of {designTools} and {logicTools}; hidden in Try, Hand again after it");
        window.ToolKey(System.Windows.Input.Key.V, down: true);
        window.Session.SetMode(EditorMode.Design);
        bool closed = !window.SettingsOpen;
        window.ShowSettings(true);
        bool opened = window.SettingsOpen && window.Session.Selection == "mute";
        var iconOptions = (System.Windows.Controls.ListBox)window.FindName("IconStyleOptions");
        Check(AppIcons.Options.Select(icon => icon.Name).SequenceEqual(new[] { "Outline", "Frost", "Indigo", "Ceramic", "Fluent" }) &&
            AppIcons.Options.All(icon => icon.Image is System.Windows.Media.Imaging.BitmapSource { PixelWidth: 256, PixelHeight: 256 }),
            "five app icon resources load at their highest resolution");
        foreach (var option in AppIcons.Options)
        {
            iconOptions.SelectedItem = option;
            Check(ReferenceEquals(window.Icon, option.Image) && AppSettings.Load(settingsPath).AppIcon == option.Name,
                $"app icon selection {option.Name} updates the window and saves settings");
        }
        iconOptions.SelectedItem = AppIcons.Find("Outline");
        window.ShowSettings(false);
        Check(closed && opened && !window.SettingsOpen, "settings open in their own window over the editor and close; the selection stays");
        window.Close();

        // Links here: a screen lists the buttons that open or hide it; a row selects that button
        var audioWindow = new EditorWindow(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json"));
        audioWindow.Session.ShowScreen("volume");
        var here = audioWindow.InspectorPanel.BehaviorLines.ToList();
        bool linksHere = here.Count == 2 && here[0].Source == "open-volume" && here[0].Text.Contains("Press") && here[1].Source == "close-volume";
        audioWindow.Session.Select(here[0].Source);
        Check(linksHere && audioWindow.Session.ActiveScreen == "audio" && audioWindow.InspectorPanel.Line?.StartsWith("Громкость |") == true,
            $"links here on Volume: {string.Join("; ", here.Select(h => h.Text))}; the row's button is selected on its own screen");
        audioWindow.Close();
        settingsDir.Delete(true);
    }

    // Design and Try at panel scale (1 px = 1 panel px); Logic fitted into the given view.
    static SKBitmap Render(EditorSession session, EditorMode mode, int width = 1280, int height = 800, Camera? camera = null, bool dots = false)
    {
        var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        camera ??= mode == EditorMode.Logic && !session.Trying
            ? SceneLayout.Fit(session, width, height, new Insets(0, 0, 0, 0))
            : new Camera(1, 0, 0);
        CanvasRenderer.Draw(canvas, session, camera.Value, null, dots);
        return bitmap;
    }

    static bool Near(SKColor color, string expected, int tolerance = 3)
    {
        var e = SKColor.Parse(expected);
        return Math.Abs(color.Red - e.Red) <= tolerance && Math.Abs(color.Green - e.Green) <= tolerance && Math.Abs(color.Blue - e.Blue) <= tolerance;
    }
}
