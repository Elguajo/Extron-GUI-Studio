using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;

// 05-016: the status bar in the window. What the problems are is checked without one, in CoreTests/StatusTests
internal static partial class Program
{
    static void CheckStatusLine(string dir)
    {
        string sample = Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json");
        string file = Path.Combine(dir, "Line.studio.json");
        File.WriteAllText(file, AudioWithWayBack().Serialize());
        bool dots = AppSettings.Current.DottedGrid;
        Loc.Instance.Language = "en";
        var window = new EditorWindow(file) { Width = 960, Height = 600, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        var session = window.Session;
        T Part<T>(string name) where T : class => (T)window.FindName(name);
        string Text(string name) => Part<TextBlock>(name).Text;
        string Problems() => $"{Text("ErrorCount")} {Text("WarningCount")}";
        void Click(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        window.UpdateLayout();

        var line = Part<FrameworkElement>("StatusLine");
        var space = Part<FrameworkElement>("Workspace");
        double top = line.TranslatePoint(new Point(), space).Y;
        Check(Math.Abs(line.ActualHeight - 28) < 1 && Math.Abs(top - space.ActualHeight) < 1 && Math.Abs(line.ActualWidth - space.ActualWidth) < 1,
            $"status bar: it lies under the canvas, not over it ({line.ActualWidth:F1} x {line.ActualHeight:F1} at {top:F1} of {space.ActualHeight:F1})");
        Check(Text("StatusPanel") == "Landscape · 1280 × 800" && Problems() == "0 0" && Text("StatusScreen") == session.Screen("home").Name &&
            Text("Status") == "" && (string)Part<Button>("StatusSave").Content == "Saved", "status bar: a clean project");
        var none = window.ProblemMenu();
        Check(none.Items.Count == 1 && !((MenuItem)none.Items[0]).IsEnabled && (string)((MenuItem)none.Items[0]).Header == "No problems" && none.Placement == PlacementMode.Top,
            "status bar: the list of a clean project says so and opens upwards");

        // The number follows every kind of edit, the arrow keys too: they refresh only the numbers of the inspector
        // The model opens what it did at the top of the right panel (05-044)
        var model = Part<Button>("PanelButton");
        var models = window.PanelMenu();
        Check(model.IsEnabled && ((string)model.ToolTip).StartsWith("Landscape", StringComparison.Ordinal) && models.PlacementTarget == model &&
            models.Items.Cast<MenuItem>().Select(entry => (string)entry.Header).SequenceEqual(["Make start page"]) && !((string)model.ToolTip).Contains("Offline"), "status bar: the model opens the start page");
        // A program with a special screen calls it by its name; without one it is offered for a project that came with it
        var built = Edition.Current;
        Edition.Current = built with { SpecialScreen = OfflinePage };
        models = window.PanelMenu();
        Check(models.Items.Cast<MenuItem>().Select(entry => (string)entry.Header).SequenceEqual(["Make start page", "Enable Offline Page"]), "status bar: and the special screen where there is one");
        models.Items.Cast<MenuItem>().Last().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Check((string)window.PanelMenu().Items.Cast<MenuItem>().Last().Header == "Disable Offline Page", "status bar: the special screen is turned on there");
        Edition.Current = built;
        Check((string)window.PanelMenu().Items.Cast<MenuItem>().Last().Header == "Disable Offline Page" && session.Undo() && window.PanelMenu().Items.Count == 1, "status bar: a project that has one can switch it off in any program");
        session.Select("open-audio");
        var rect = session.RectOf("open-audio");
        session.SetRect("open-audio", rect with { X = 0 });
        Check(Problems() == "0 0" && Text("StatusScreen").EndsWith("selected: 1"), "status bar: the number of selected layers");
        window.EditKey(Key.Left, ModifierKeys.None);
        Check(session.RectOf("open-audio").X == -1 && Problems() == "0 1" &&
            AutomationProperties.GetName(Part<Button>("StatusProblems")) == "Problems: errors 0, warnings 1", "status bar: a nudge past the edge is counted at once");
        Check((string)Part<Button>("StatusSave").Content == "● Not saved", "status bar: an edit is not saved yet");

        session.ShowScreen("audio");
        var item = (MenuItem)window.ProblemMenu().Items[0];
        Check(((string)item.Header).StartsWith(session.Layer("open-audio")!.Name) && item.InputGestureText == session.Screen("home").Name && item.IsEnabled,
            "status bar: a problem names its layer and screen");
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Check(session.ActiveScreen == "home" && session.Selection == "open-audio", "status bar: a click on a problem leads to its layer");

        Loc.Instance.Language = "ru";
        Check((string)Part<Button>("StatusSave").Content == "● Не сохранено" && Text("StatusScreen").Contains("выбрано: 1"), "status bar: its words follow the language");
        window.UpdateLayout();
        var save = Part<FrameworkElement>("StatusSave");
        double left = save.TranslatePoint(new Point(save.ActualWidth, 0), line).X, right = Part<FrameworkElement>("StatusScreen").TranslatePoint(new Point(), line).X;
        var zoom = Part<FrameworkElement>("ZoomBar");
        double end = zoom.TranslatePoint(new Point(zoom.ActualWidth, 0), line).X;
        Check(right - left > 150 && end <= line.ActualWidth, $"status bar: the smallest window has room for all of it and a message ({left:F0}, {right:F0}, {end:F0} of {line.ActualWidth:F0})");
        Loc.Instance.Language = "en";
        Click(Part<Button>("StatusSave"));
        Check(!window.Modified && (string)Part<Button>("StatusSave").Content == "Saved" &&
            new EditorSession(Document.Read(File.ReadAllText(file))).RectOf("open-audio").X == -1,
            "status bar: a click saves the project");
        session.Undo();
        Check(Problems() == "0 0" && (string)Part<Button>("StatusSave").Content == "● Not saved", "status bar: undo takes the warning away");
        session.Redo();  // as saved, so closing asks nothing

        // Numbers used twice (05-112): the list names the number and the layer
        var twice = JsonNode.Parse(AudioWithWayBack().Serialize())!;
        foreach (var layer in twice["document"]!["pages"]![0]!["layers"]!.AsArray().Concat(twice["document"]!["popups"]![0]!["layers"]!.AsArray()).Take(2))
            layer!["integrations"] = JsonNode.Parse("""{"acme":{"ids":{"join":7}}}""");
        string wrong = Path.Combine(dir, "Wrong numbers.json");
        File.WriteAllText(wrong, twice.ToJsonString());
        window.Open(wrong);
        var lines = window.ProblemMenu().Items.Cast<MenuItem>().Take(2).ToList();
        Check(Problems() == "0 2" && lines.All(entry => ((string)entry.Header).EndsWith(": join 7 is used more than once") && entry.IsEnabled), "status bar: numbers used twice are warnings that lead to their layers");
        window.Open(file);
        session = window.Session;

        // The pointer. A test cannot place the mouse, so the view brings each spot under it
        var surface = Part<FrameworkElement>("Surface");
        var mouse = Mouse.GetPosition(surface);
        string Over(double x, double y)
        {
            window.View = new Camera(.5, mouse.X - x / 2, mouse.Y - y / 2);
            surface.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseMoveEvent });
            return Text("StatusPointer");
        }
        Check(Over(112.5, 218.5) == "X 112  Y 218" && Over(1279.5, 799.5) == "X 1279  Y 799" && Over(1280 + SceneLayout.Gap + 10.5, 20.5) == "X 10  Y 20" && Over(-20, 20) == "",
            "status bar: the pointer in the pixels of the screen under it, nothing between screens");
        Over(112.5, 218.5);
        surface.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseLeaveEvent });
        Check(Text("StatusPointer") == "", "status bar: no pointer once the mouse has left the canvas");

        var grid = Part<ToggleButton>("StatusGrid");
        grid.IsChecked = !dots;
        Click(grid);
        Check(AppSettings.Current.DottedGrid == !dots && AppSettings.Load(AppSettings.DefaultPath).DottedGrid == !dots, "status bar: the grid is switched and kept");
        var other = Part<ToggleButton>("GridSwitch");
        other.IsChecked = dots;
        Click(other);
        Check(AppSettings.Current.DottedGrid == dots && grid.IsChecked == dots, "status bar: the grid's button follows Settings");
        var keyClick = Part<ToggleButton>("KeyClickSwitch");
        foreach (bool on in new[] { true, false })
        {
            keyClick.IsChecked = on;
            Click(keyClick);
            Check(AppSettings.Current.KeyByClick == on && AppSettings.Load(AppSettings.DefaultPath).KeyByClick == on && AppSettings.Current.DottedGrid == dots, $"settings: a click sets the key object, switched {(on ? "on" : "off")} and kept");
        }

        // 05-137: what turns a switch without a click, as a screen reader does, is kept too
        window.CommandOf("SettingsCommand").Run();
        foreach (var (name, read) in new (string, Func<AppSettings, bool>)[]
        {
            ("GridSwitch", s => s.DottedGrid), ("HoverSwitch", s => s.HoverOutline), ("KeyClickSwitch", s => s.KeyByClick),
            ("NotesSwitch", s => s.ToolNotes), ("ReopenSwitch", s => s.ReopenLast), ("NumbersSwitch", s => s.LayerNumbers), ("StatusGrid", s => s.DottedGrid)
        })
        {
            bool was = read(AppSettings.Current);
            Turn(name);
            Check(read(AppSettings.Current) == !was && read(AppSettings.Load(AppSettings.DefaultPath)) == !was, $"switches: {name} turned without a click is kept");
            Turn(name);
            Check(read(AppSettings.Current) == was && read(AppSettings.Load(AppSettings.DefaultPath)) == was, $"switches: {name} turned back");
        }
        window.ShowSettings(false);
        var outline = window.CommandOf("OutlineView");
        Turn("StatusOutline");
        Check(outline.On!() == true, "switches: the outline view turned without a click is shown");
        window.CommandOf("LogicCommand").Run();
        bool dimmed = !Part<ToggleButton>("StatusOutline").IsEnabled;
        window.CommandOf("DesignCommand").Run();
        Check(dimmed && outline.On!() == true && Part<ToggleButton>("StatusOutline").IsChecked == true, "switches: Logic dims the outline view and does not turn it off");
        Turn("StatusOutline");
        Check(outline.On!() == false, "switches: the outline view turned back");
        void Turn(string name) => ((System.Windows.Automation.Provider.IToggleProvider)new System.Windows.Automation.Peers.ToggleButtonAutomationPeer(Part<ToggleButton>(name))).Toggle();

        // A message stays through an edit and goes by itself
        window.Say("Copied: 8101\nmore");
        session.Select(null);
        bool said = Text("Status") == "Copied: 8101";
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
        Check(said && Text("Status") == "", "status bar: a message shows its first line and leaves by itself");

        session.StartTry();
        bool finger = Text("Status").StartsWith("Try · ") && new[] { "StatusProblems", "StatusScreen", "StatusPointer" }.All(name => Part<UIElement>(name).Visibility == Visibility.Collapsed);
        session.StopTry();
        Check(finger && Text("Status") == "" && Part<UIElement>("StatusProblems").Visibility == Visibility.Visible, "status bar: Try shows its page and the way out, then all is back");
        Check(line.Visibility == Visibility.Visible, "status bar: it stays in the editor");
        window.ShowWelcome();
        Check(line.Visibility == Visibility.Collapsed, "status bar: the home page has none");
        window.Close();

        // A sample is not overwritten: its state says so
        window = new EditorWindow(sample);
        Check((string)Part<Button>("StatusSave").Content == "Example", "status bar: a sample is called an example");
        window.Close();

        // Damaged links: one still has its button, the other has lost it
        var data = JsonNode.Parse(File.ReadAllText(sample))!.AsObject();
        var links = data["document"]!["links"]!.AsArray();
        links[0]!["target"] = "page-404";
        links[1]!["source"] = "button-404";
        File.WriteAllText(file, data.ToJsonString());
        window = new EditorWindow(file);
        // After them the screens these links led to are told of
        var broken = window.ProblemMenu().Items.Cast<MenuItem>().Take(2).ToList();
        Check(Text("ErrorCount") == "2" && Text("WarningCount") == "2" && broken.Count == 2 && broken.Count(problem => problem.IsEnabled) == 1 &&
            broken.Single(problem => !problem.IsEnabled).Header is "A link has lost its button, Try is blocked", "status bar: broken links are errors, only one with a button leads anywhere");
        window.Close();
    }
}
