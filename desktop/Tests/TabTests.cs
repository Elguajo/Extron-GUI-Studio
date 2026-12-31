using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;
using Editor.Windows;

// 05-054: the project tabs in the top bar, as Figma's.
internal static partial class Program
{
    static void CheckTabs(string dir)
    {
        var saved = AppSettings.Current;
        saved.Panels.Clear();
        saved.RecentProjects = [];
        saved.Language = Loc.Instance.Language = "en";
        string sample = Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json");
        string[] files = [.. new[] { "One", "Two", "Three" }.Select(name => Path.Combine(dir, name + ".studio.json"))];
        foreach (var file in files) File.Copy(sample, file, true);
        const ModifierKeys ctrl = ModifierKeys.Control, shift = ModifierKeys.Shift;

        var window = new EditorWindow(null) { ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        T Part<T>(string name) where T : class => (T)window.FindName(name);
        void Settle() { window.UpdateLayout(); window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); }
        string Names() => string.Join(" ", window.Projects.Select(one => (one.Current ? "*" : "") + one.Name));
        RadioButton Drawn(ProjectTab one)
        {
            Settle();
            return (RadioButton)VisualTreeHelper.GetChild(Part<ItemsControl>("ProjectTabs").ItemContainerGenerator.ContainerFromItem(one), 0);
        }
        Button Cross(ProjectTab one) { var drawn = Drawn(one); return (Button)drawn.Template.FindName("Cross", drawn); }
        void Click(ButtonBase button) { button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Settle(); }

        Check(window.WelcomeOpen && Names() == "" && Part<Button>("NewTabButton").IsVisible && !window.CommandOf("CloseTab").Can && !window.CommandOf("NextTab").Can,
            "tabs: the home page is not a tab, there is nothing to close");
        window.Open(files[0]);
        window.Open(files[1]);
        window.Open(files[2]);
        Check(Names() == "One Two *Three" && Part<Button>("NewTabButton").IsVisible && window.Title.StartsWith("Three.studio.json"), "tabs: every project opened gets its own, at the end");
        window.Open(files[1].ToUpperInvariant());
        Check(Names() == "One *Two Three" && window.Session == window.Projects[1].Session, "tabs: a project already open is shown, not opened twice");

        // Each is left as it was: the history, the selection, the mode, the view, the mark
        var second = window.Projects[1];
        window.Session.Select("open-audio");
        window.Session.Nudge(7, 0);
        double moved = window.Session.RectOf("open-audio").X;
        window.View = new(2, -300, -120);
        window.ShowTab(window.Projects[0]);
        Check(Names() == "*One Two Three" && !window.Modified && !window.Session.CanUndo && window.Session.RectOf("open-audio").X == moved - 7 && second.Modified &&
            Directory.GetFiles(dir, ".Two.*.draft").Length == 1, "tabs: another project is untouched, the unsaved one keeps its mark and its draft");
        window.Session.SetMode(EditorMode.Logic);
        window.ShowTab(second);
        Check(window.Modified && window.Session.CanUndo && window.Session.Selection == "open-audio" && window.Session.RectOf("open-audio").X == moved &&
            window.Session.Mode == EditorMode.Design && window.View is { Scale: 2, X: -300, Y: -120 }, "tabs: back in a project all is as it was left");
        var drawn = Drawn(second);
        Check(((UIElement)drawn.Template.FindName("Dot", drawn)).IsVisible && !Cross(second).IsVisible && second.Spoken == "Two, not saved" && drawn.IsChecked == true &&
            Drawn(window.Projects[0]).IsChecked == false && Cross(window.Projects[0]) is { IsVisible: false }, "tabs: a dot marks what is not saved, for a screen reader in words");
        Check(window.Session.Undo() && !second.Modified && Cross(second).IsVisible && window.Session.Redo(), "tabs: the cross is back after the step back");
        window.ShowTab(window.Projects[0]);
        Check(window.Session.Mode == EditorMode.Logic, "tabs: the mode is the project's own");
        window.CommandOf("TryCommand").Run();
        window.ShowTab(second);
        Check(!window.Projects[0].Session.Trying && !window.Session.Trying, "tabs: Try ends when its project is left");

        // The keys
        Check(window.EditKey(Key.Tab, ctrl) && Names() == "One Two *Three" && window.EditKey(Key.Tab, ctrl) && Names() == "*One Two Three" &&
            window.EditKey(Key.Tab, ctrl | shift) && Names() == "One Two *Three", "tabs: Ctrl+Tab goes round, with Shift back");
        Click(Part<Button>("NewTabButton"));
        Check(!window.WelcomeOpen && Names() == "One Two Three *Untitled" && window.Session.Blank && window.PresetsShown, "tabs: the plus opens an empty canvas beside the projects");
        Check(window.EditKey(Key.W, ctrl) && Names() == "One Two *Three", "tabs: an empty canvas closes without a question");
        window.CommandOf("StartScreen").Run();
        Check(window.WelcomeOpen && Names() == "One Two Three" && !window.EditKey(Key.W, ctrl) && Names() == "One Two Three", "tabs: on the home page they stay, none is the current one and Ctrl+W closes none");
        Check(window.EditKey(Key.Tab, ctrl) && !window.WelcomeOpen && Names() == "*One Two Three", "tabs: Ctrl+Tab leads from the home page to the first");
        window.ShowWelcome();
        Click(Cross(window.Projects[2]));
        Check(window.WelcomeOpen && Names() == "One Two", "tabs: one closed from the home page leaves it open");
        window.Open(files[2]);
        window.ShowWelcome();
        Drawn(window.Projects[0]).IsChecked = true;  // what a screen reader does
        Check(!window.WelcomeOpen && Names() == "*One Two Three", "tabs: a tab chosen on the home page is shown and the page goes");

        // A drag past the middle of the neighbour
        var first = window.Projects[0];
        double width = first.Width;
        window.DragTab(first, width * 1.4);
        bool stayed = Names() == "*One Two Three";
        window.DragTab(first, width * 1.6);
        bool one = Names() == "Two *One Three";
        window.DragTab(first, width * 1.6);
        bool still = Names() == "Two *One Three";
        window.DragTab(first, width * 9);
        Check(stayed && one && still && Names() == "Two Three *One", "tabs: a dragged tab changes places past its neighbour's middle");
        window.DragTab(first, -50);
        Check(Names() == "*One Two Three", "tabs: and comes back to the front");

        // The mouse: what was pressed decides
        void Down(FrameworkElement on, MouseButton button) =>
            on.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, button) { RoutedEvent = Mouse.PreviewMouseDownEvent });
        var third = window.Projects[2];
        Down((FrameworkElement)Drawn(third).Template.FindName("Panel", Drawn(third)), MouseButton.Left);
        bool pressed = Names() == "One Two *Three";
        Down(Cross(first), MouseButton.Left);
        Check(pressed && Names() == "One Two *Three", "tabs: a press shows a tab, a press on another's cross does not");
        window.Open(sample);
        Down(Drawn(window.Project!), MouseButton.Middle);
        Check(Names() == "One Two *Three", "tabs: the middle button closes");
        window.ShowTab(first);

        // Closing
        string disk = File.ReadAllText(files[1]);
        Answer(() => window.CloseTab(second), dialog =>
        {
            Check(window.Project == second, "tabs: the question comes with its project in sight");
            Press(dialog, "CancelButton");
        });
        Check(Names() == "One *Two Three" && second.Modified, "tabs: Cancel keeps the project open");
        window.ShowTab(first);
        Answer(() => window.CloseTab(second), dialog => Press(dialog, "SecondaryButton"));
        Settle();
        Check(Names() == "*One Three" && File.ReadAllText(files[1]) == disk && Directory.GetFiles(dir, ".Two.*").Length == 0, "tabs: without saving the file stays, the draft goes and the project in work is shown again");
        Click(Cross(first));
        Check(Names() == "*Three" && Directory.GetFiles(dir, ".One.*").Length == 0, "tabs: the cross closes a project, the next one is shown");
        window.Open(files[0]);
        window.CloseTab(window.Project!);
        Check(Names() == "*Three", "tabs: after the last one the one before it");
        window.CloseTab(window.Project!);
        Check(window.WelcomeOpen && Names() == "" && window.Project is null && !window.Modified, "tabs: the last project closed leaves the home page");

        // Closing the window asks about each
        foreach (var file in files) { window.Open(file); window.Session.AddScreen(false); }
        disk = File.ReadAllText(files[2]);
        int asked = 0;
        void Next(params string[] buttons)
        {
            if (buttons.Length == 0) return;
            window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
            {
                asked++;
                Next(buttons[1..]);
                Press(PresentationSource.CurrentSources.OfType<PresentationSource>().Select(s => s.RootVisual).OfType<Dialog>().Single(), buttons[0]);
            });
        }
        Next("SecondaryButton", "CancelButton");
        window.Close();
        Check(asked == 2 && window.IsVisible && window.Projects.Count == 3 && window.Projects.All(open => open.Modified), "tabs: Cancel for one keeps the window and every project");
        asked = 0;
        Next("SecondaryButton", "PrimaryButton", "SecondaryButton");
        window.Close();
        Check(asked == 3 && !window.IsVisible && File.ReadAllText(files[2]) == disk && File.ReadAllText(files[1]) != disk && Directory.GetFiles(dir, ".*.draft").Length == 0 &&
            Directory.GetFiles(dir, ".*.owner").Length == 0, "tabs: the window asks about each project and leaves nothing beside the files");

        // The room: from the usual edge of the left side panel to the search, shared once it is short
        window = new EditorWindow(files[0]) { ShowActivated = false, ShowInTaskbar = false, Width = 1440 };
        window.Show();
        Settle();
        double Left(string name) => Part<FrameworkElement>(name).TranslatePoint(new Point(), Part<FrameworkElement>("TopBar")).X;
        double Right(string name) => Left(name) + Part<FrameworkElement>(name).ActualWidth;
        bool Between() => Math.Abs(Left("TopTabs") - Right("LeftPanel")) < 1 && Math.Abs(Right("TopTabs") - (Left("FindButton") - 8)) < 1;
        Check(Between(), $"tabs: from the left panel's edge to the search ({Left("TopTabs"):0.#}–{Right("TopTabs"):0.#} of {Right("LeftPanel"):0.#}–{Left("FindButton"):0.#})");
        // The right panel wider, folded and detached: the end of the row stays in place
        double end = Right("TopTabs"), inspector = Left("RightPanel");
        window.WidenSide("RightPanel", inspector - 120);
        Settle();
        Check(Left("RightPanel") < inspector - 50 && Right("TopTabs") == end, $"tabs: the row ends in the same place while the right panel is widened ({end:0.#}, {Right("TopTabs"):0.#})");
        window.UsualSide("RightPanel");
        window.CommandOf("InspectorBar").Run();
        Settle();
        bool folded = Right("TopTabs") == end;
        window.CommandOf("InspectorBar").Run();
        window.DetachSide("RightPanel", true);
        Settle();
        Check(folded && Right("TopTabs") == end, "tabs: and once that panel is folded or detached");
        window.DetachSide("RightPanel", false);
        Settle();
        Loc.Instance.Language = "ru";
        Settle();
        Check(Between(), "tabs: the same with Russian names");
        Loc.Instance.Language = "en";
        // The left panel wider, folded, detached, hidden and with the right one beside it: the start of the row stays in place
        double start = Left("TopTabs"), usual = Right("LeftPanel");
        var strayed = new List<string>();
        void Stays(string what)
        {
            Settle();
            if (Left("TopTabs") != start || Right("TopTabs") != end) strayed.Add($"{what} {Left("TopTabs"):0.#}–{Right("TopTabs"):0.#}");
        }
        window.WidenSide("LeftPanel", usual + 120);
        Stays("wider");
        bool wider = Right("LeftPanel") > usual + 50;
        window.DetachSide("LeftPanel", true);
        Stays("wider and detached");
        window.DetachSide("LeftPanel", false);
        window.UsualSide("LeftPanel");
        window.DetachSide("LeftPanel", true);
        Stays("detached");
        window.DetachSide("LeftPanel", false);
        window.CommandOf("LayersBar").Run();
        Stays("folded");
        window.CommandOf("LayersBar").Run();
        window.CommandOf("CanvasOnly").Run();
        Stays("hidden");
        window.CommandOf("CanvasOnly").Run();
        window.DetachSide("RightPanel", false, DockSide.Left);
        Stays("both at the left");
        window.DetachSide("RightPanel", false, DockSide.Right);
        Stays("back");
        Check(wider && strayed.Count == 0 && Right("TopTools") <= start && Between(), $"tabs: the row starts in the same place whatever the left panel does ({start:0.#}, buttons to {Right("TopTools"):0.#}) {string.Join("; ", strayed)}");
        Check(window.Projects[0].Width == 200, "tabs: one is no wider than it needs");
        for (int i = 0; i < 9; i++)
        {
            string file = Path.Combine(dir, $"Many-{i}.studio.json");
            File.Copy(sample, file, true);
            window.Open(file);
        }
        window.Width = window.MinWidth;
        Settle();
        Check(window.Projects.Sum(open => open.Width) <= Part<FrameworkElement>("TopTabs").ActualWidth - 34 && window.Project!.Width == 120 && window.Projects[0].Width < 60 &&
            Right("NewTabButton") <= Right("TopTabs") && Between(), $"tabs: ten fit the narrowest window, the shown one keeps its name ({window.Projects[0].Width:0})");
        window.Close();
        saved.RecentProjects = [];
    }

    // 05-054: a new project is an empty canvas, its touch panel is chosen in the right panel, as a frame's size in Figma
    static void CheckNewCanvas(string dir)
    {
        var saved = AppSettings.Current;
        saved.Panels.Clear();
        saved.RecentProjects = [];
        saved.LastProject = null;
        saved.Language = Loc.Instance.Language = "en";
        const ModifierKeys ctrl = ModifierKeys.Control;
        string spares = Path.Combine(Path.GetDirectoryName(AppSettings.DefaultPath)!, "Untitled");
        int Spares() => Directory.Exists(spares) ? Directory.GetFiles(spares).Length : 0;

        var window = new EditorWindow(null) { ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        T Part<T>(string name) where T : class => (T)window.FindName(name);
        void Settle() { window.UpdateLayout(); window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); }
        string Names() => string.Join(" ", window.Projects.Select(one => (one.Current ? "*" : "") + one.Name));
        bool Can(string id) => window.CommandOf(id).Can;
        Button Row(string name)
        {
            Settle();
            var rows = Part<ItemsControl>("PresetRows");
            return (Button)VisualTreeHelper.GetChild(rows.ItemContainerGenerator.ContainerFromItem(window.Presets.Single(one => one.Name == name)), 0);
        }
        void Click(ButtonBase button) { button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Settle(); }

        // Empty: no page, no panel, nothing to edit, and no question asked
        Check(window.EditKey(Key.N, ctrl) && !window.WelcomeOpen && Names() == "*Untitled" && window.Title == "Untitled — Jilo" && window.ActiveTool == "Canvas", "canvas: Ctrl+N gives an empty one with its tool in hand");
        Settle();
        Check(Part<UIElement>("PresetPanel").IsVisible && !window.InspectorPanel.IsVisible && window.InspectorPanel.Line is null &&
            string.Join(", ", window.Presets.Select(one => $"{one.Name} {one.Size} {one.Can}")) == "Landscape 1280 × 800 True, Portrait 320 × 480 True, Full HD 1920 × 1080 True, Tablet 1024 × 768 True", "canvas: the right panel offers the touch panels with their sizes");
        Check(Part<ItemsControl>("ScreenRows").Items.Count == 0 && Part<ItemsControl>("LayerRows").Items.Count == 0 && (string)Part<ToggleButton>("ScreensHead").Content == "Screens" &&
            Part<TextBlock>("StatusPanel").Text == "No canvas preset" && Part<TextBlock>("StatusScreen").Text == "" && !Part<UIElement>("StatusSave").IsVisible, "canvas: no page, layer or model is named before the choice");
        Check(!new[] { "SaveProject", "SaveAs", "Undo", "Redo", "NewPage", "AddButton", "SelectAll", "LogicCommand", "TryCommand", "CustomizeSections" }.Any(Can) && Can("AddCanvas") && Can("CloseTab") && Can("NewCommand") &&
            !Part<UIElement>("TryButton").IsEnabled && !Part<UIElement>("LogicMode").IsEnabled && !Part<UIElement>("ButtonTool").IsEnabled && Part<UIElement>("CanvasTool").IsEnabled, "canvas: what needs a page waits for the panel");
        Check(!window.ToolKey(Key.B, true) && window.ActiveTool == "Canvas" && window.ToolKey(Key.V, true) && window.ActiveTool == "Move" && window.PresetsShown && window.ToolKey(Key.F, true) && window.ActiveTool == "Canvas", "canvas: F takes the tool, a control's key does nothing yet");
        using (var bitmap = new SkiaSharp.SKBitmap(600, 400))
        using (var canvas = new SkiaSharp.SKCanvas(bitmap))
        {
            window.Paint(canvas);
            Check(Enumerable.Range(0, 600).All(x => bitmap.GetPixel(x, 200) != SkiaSharp.SKColors.White), "canvas: no page is drawn");
        }
        window.Press(new Point(300, 200), ModifierKeys.None);
        window.DragTo(new Point(301, 200), ModifierKeys.None);  // where the click ends, whatever the real mouse did
        window.Release();
        Check(window.Session.Blank && Part<TextBlock>("Status").Text.StartsWith("Choose a canvas preset on the right or draw") && !window.Gesture && window.ActiveTool == "Canvas", "canvas: a click on it makes nothing and says how");
        window.EditKey(Key.N, ctrl);
        Check(Names() == "*Untitled", "canvas: a second Ctrl+N does not pile up empty ones");

        // The choice, back and forth
        Click(Row("Portrait"));
        var session = window.Session;
        Check(!session.Blank && session.Size == new CanvasSize(320, 480) && session.Screens is [{ Name: "Page 1" }] && window.ActiveTool == "Move" && !window.PresetsShown &&
            window.InspectorPanel.IsVisible && window.InspectorPanel.Line!.StartsWith("Page 1") && Part<TextBlock>("StatusPanel").Text == "Portrait · 320 × 480", "canvas: a click gives it the panel and the first page");
        Check(!window.Modified && Can("SaveProject") && window.View.Scale > 0.5 && Part<Button>("StatusSave").Content is "● Not saved" && Spares() == 0, "canvas: nothing is made yet, so closing would not ask, but it can be saved");
        Check(window.EditKey(Key.Z, ctrl) && session.Blank && window.PresetsShown && Can("Redo") && window.EditKey(Key.Z, ctrl | ModifierKeys.Shift) && !session.Blank && session.Size.Width == 320, "canvas: undo takes the panel away, redo brings it back");
        window.EditKey(Key.Z, ctrl);
        Click(Row("Landscape"));
        Check(session.Size.Width == 1280 && !session.CanRedo && window.Session == session, "canvas: after undo another panel can be chosen");

        // With a panel the tool adds pages of the same one
        window.ToolKey(Key.F, true);
        Check(window.PresetsShown && Row("Landscape").IsEnabled && !Row("Portrait").IsEnabled && window.Presets.Single(one => one.Current).Name == "Landscape", "canvas: in a project its own panel is marked, the other one is off");
        window.TakePreset("portrait");
        Check(session.Size.Width == 1280 && session.Screens.Count == 1, "canvas: a project keeps its panel");
        Click(Row("Landscape"));
        window.ToolKey(Key.F, true);
        window.Press(new Point(500, 300), ModifierKeys.None);
        window.Release();
        Check(session.Screens.Count == 3 && session.Screen(session.ActiveScreen).Name == "Page 3" && window.ActiveTool == "Move" && !window.PresetsShown, "canvas: the panel or a press on the canvas adds a page, once");
        window.ToolKey(Key.F, true);
        Check(window.ToolKey(Key.Escape, true) && !window.PresetsShown && window.InspectorPanel.IsVisible, "canvas: Esc puts the tool away, the properties are back");
        window.CommandOf("InspectorBar").Run();
        window.ToolKey(Key.F, true);
        Settle();
        Check(Part<UIElement>("PresetPanel").IsVisible, "canvas: the tool unfolds the right panel");
        window.Session.SetMode(EditorMode.Logic);
        Check(!window.PresetsShown && window.ActiveTool == "Move" && !window.ToolKey(Key.F, true), "canvas: the tool belongs to Design");
        window.Session.SetMode(EditorMode.Design);

        // Its work is kept among the editor's own files until it has one
        Check(window.Modified && Spares() == 0, "canvas: made pages are unsaved work");
        window.FlushDraft();
        Check(Directory.GetFiles(spares).Where(file => !Path.GetFileName(file).StartsWith('.')).ToList() is [var copy] && copy.EndsWith(".jilo"), "canvas: a safety copy is kept, as a .jilo");
        session.Undo();
        window.FlushDraft();
        Check(ProjectFile.Abandoned(spares).Count == 0 && Spares() == 2 && Document.Read(File.ReadAllText(Directory.GetFiles(spares, "*.jilo").Single(file => !Path.GetFileName(file).StartsWith('.')))).Serialize() == session.Document.Serialize(), "canvas: the copy follows the edits and belongs to this window");
        window.NewCanvas();
        Check(Names() == "Untitled *Untitled 2" && window.Session.Blank, "canvas: the next one has a number");
        window.CloseTab(window.Project!);
        Reject(() => window.SaveProject(), "canvas: saving needs a file name");
        string file = Path.Combine(dir, "Lobby.studio.json");
        window.SaveProject(file);
        Check(Names() == "*Lobby" && !window.Modified && session.Document.Name == "Lobby" && Document.Read(File.ReadAllText(file)).Name == "Lobby" && Spares() == 0 && saved.LastProject == file, "canvas: the first saving names the project and takes the copy away");
        while (session.CanUndo) session.Undo();
        Check(!session.Blank && session.Document.Name == "Lobby" && session.Screens.Count == 1 && session.Redo() && session.Document.Name == "Lobby", "canvas: no undo leads out of a saved project or back to its old name");
        window.SaveProject();

        // Closing asks once there is something to lose
        window.NewCanvas();
        window.TakePreset("landscape");
        window.CloseTab(window.Project!);
        Check(Names() == "*Lobby", "canvas: an untouched one closes without a question");
        window.NewCanvas();
        window.TakePreset("landscape");
        window.Session.AddLayer("button", new PixelRect(10, 20, 120, 42));
        window.FlushDraft();
        Answer(() => window.CloseTab(window.Project!), dialog => Press(dialog, "SecondaryButton"));
        Check(Names() == "*Lobby" && Spares() == 0, "canvas: without saving nothing is left behind");
        window.Close();

        // Drawn at any size, as a frame in Figma
        window = new EditorWindow(null) { ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        window.NewCanvas();
        Settle();
        window.View = new(0.5, 40, 30);
        window.Press(new Point(400, 200), ModifierKeys.None);
        window.DragTo(new Point(700, 350), ModifierKeys.None);
        using (var bitmap = new SkiaSharp.SKBitmap(900, 600))
        using (var canvas = new SkiaSharp.SKCanvas(bitmap))
        {
            window.Paint(canvas);
            Check(window.Session.Blank && window.Gesture && bitmap.GetPixel(550, 280) == SkiaSharp.SKColors.White && bitmap.GetPixel(390, 280) != SkiaSharp.SKColors.White, "own size: the drag shows the canvas, nothing is made yet");
        }
        window.EditKey(Key.Escape, ModifierKeys.None);
        Check(window.Session.Blank && !window.Gesture && window.ActiveTool == "Canvas", "own size: Esc drops it, the tool stays");
        window.Press(new Point(700, 350), ModifierKeys.None);
        window.DragTo(new Point(400, 200), ModifierKeys.None);
        window.Release();
        Settle();
        Check(window.Session.Size == new CanvasSize(600, 300) && window.View is { Scale: 0.5, X: 400, Y: 200 } && window.ActiveTool == "Move" && !window.PresetsShown, "own size: it lies where it was drawn, from any corner");
        var panel = window.InspectorPanel.Sections.Single(section => section.Key == "Panel");
        Check(panel.Rows is [FieldPair { LeftValue: "Custom size" }, FieldPair { LeftValue: "600", RightValue: "300", LeftProperty: "canvas.width", RightProperty: "canvas.height" }] &&
            Part<TextBlock>("StatusPanel").Text == "Custom size · 600 × 300", "own size: its width and height are fields in the right panel");
        window.ToolKey(Key.F, true);
        window.Press(new Point(100, 500), ModifierKeys.None);
        window.Release();
        Check(window.Session.Screens.Count == 2 && window.Session.Size.Width == 600, "own size: the next page has the same size");
        window.ToolKey(Key.F, true);
        Check(window.Presets.All(one => one is { Can: true, Current: false }) && Part<TextBlock>("PresetNote").Text.StartsWith("The canvas has its own size"), "own size: any touch panel can still be chosen");
        Click(Row("Portrait"));
        Check(window.Session.Document.Preset == "portrait" && window.Session.Screens.Count == 2 && !window.PresetsShown && window.EditKey(Key.Z, ctrl) && window.Session.Size.Width == 600, "own size: chosen, it takes the pages over, one step back");
        string own = Path.Combine(dir, "Own.studio.json");
        window.SaveProject(own);
        window.CloseTab(window.Project!);
        window.Open(own);
        Check(window.Session.Size == new CanvasSize(600, 300) && window.Session.Screens.Count == 2 && window.Session.Document.Name == "Own" && !window.Modified, "own size: it is in the file");
        window.Close();
        PixelRect Drawn(double x, double y, bool shift, bool alt) => Editor.Canvas.DrawCanvasTool.RectFor(100, 100, x, y, shift, alt);
        Check(Drawn(160, 130, false, false) == new PixelRect(100, 100, 60, 30) && Drawn(40, 70, true, false) == new PixelRect(40, 40, 60, 60) && Drawn(160, 130, false, true) == new PixelRect(40, 70, 120, 60) &&
            Drawn(100, 130, false, false).Width == 1 && Drawn(99999, 130, false, false).Width == 10000, "own size: Shift is square, Alt from the middle, within the limits");

        // The editor ended without closing: the next start brings the work back
        Directory.CreateDirectory(spares);
        var left = Document.Create("portrait", "Untitled").AddPage("Lost").Document;
        ProjectFile.Create(Path.Combine(spares, "lost.studio.json"), left).Dispose();
        File.WriteAllText(Path.Combine(spares, "broken.studio.json"), "{");
        window = new EditorWindow(null) { ShowActivated = false, ShowInTaskbar = false };
        window.Start(null);
        Check(Names() == "*Untitled" && window.Modified && window.Session.Document.Serialize() == left.Serialize() && File.Exists(Path.Combine(spares, "broken.studio.json")), "canvas: an unsaved project of an earlier version (.studio.json) comes back after a crash, a broken copy stays on disk");
        window.Session.AddScreen(false);
        window.Session.Undo();
        Check(window.Modified && !window.Session.CanUndo, "canvas: it stays unsaved whatever is undone");
        Answer(window.Close, dialog => Press(dialog, "SecondaryButton"));
        Check(ProjectFile.Abandoned(spares) is [var only] && only.EndsWith("broken.studio.json"), "canvas: refused, it goes for good");
        File.Delete(Path.Combine(spares, "broken.studio.json"));
        ProjectFile.Create(Path.Combine(spares, "lost.jilo"), left).Dispose();
        window = new EditorWindow(null) { ShowActivated = false, ShowInTaskbar = false };
        window.Start(null);
        Check(Names() == "*Untitled" && window.Modified && window.Session.Document.Serialize() == left.Serialize(), "canvas: a .jilo copy comes back too");
        Answer(window.Close, dialog => Press(dialog, "SecondaryButton"));
        Check(ProjectFile.Abandoned(spares).Count == 0, "canvas: refused, it goes too");
        saved.RecentProjects = [];
        saved.LastProject = null;
    }
}
