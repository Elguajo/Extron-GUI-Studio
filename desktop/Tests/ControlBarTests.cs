using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Extron.Studio.Core;
using Extron.Studio.Core.Panels;
using Extron.Studio.Windows;

// 05-037: the Control Panel in a shown window. Its items follow the selection, edit it as the right card does and are
// arranged by the user, Design and Logic apart.
internal static partial class Program
{
    static void CheckControlBar(string dir)
    {
        var saved = AppSettings.Current;
        saved.Panels.Clear();
        saved.Toolbar = null;
        saved.ControlBar.Clear();
        saved.ControlBarHidden = false;
        saved.DottedGrid = true;
        saved.Language = Loc.Instance.Language = "en";
        var window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false, Width = 1600, Height = 860 };
        window.Show();
        window.UpdateLayout();
        var w = window.Session;
        string untouched = w.Document.Serialize();
        T Part<T>(string name) => (T)window.FindName(name);
        var strip = Part<Border>("ControlStrip");
        var chips = Part<WrapPanel>("ControlChips");
        var list = Part<StackPanel>("CustomizeList");
        void Settle() { window.UpdateLayout(); window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); }
        // Windows keeps a window no wider than the screen, and the CI server has 1024: there the content is given its width
        void Width(double width) { window.Width = Part<FrameworkElement>("TopRoot").Width = width; Settle(); }
        Width(1600);
        void Click(ButtonBase button) { button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Settle(); }
        // A list closes by itself when another program's window comes forward, so it is looked at before that can happen
        void Open(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        static IEnumerable<T> Inside<T>(DependencyObject at) where T : DependencyObject => LogicalTreeHelper.GetChildren(at).OfType<DependencyObject>()
            .SelectMany(child => Inside<T>(child).Concat(child is T found ? [found] : []));
        TextBox Field(string item, string path) => Inside<TextBox>(window.BarContent(item)).Where(box => Equals(box.Tag, path)).OrderByDescending(box => box.IsVisible).First();
        Button Named(string item, string tip) => Inside<Button>(window.BarContent(item)).First(button => ((string)button.ToolTip).StartsWith(tip, StringComparison.Ordinal));
        string Who() => $"{Part<TextBlock>("ControlName").Text} | {Part<TextBlock>("ControlKindText").Text}";
        string Shown() => string.Join(" ", window.BarNow);
        // As typed into the field and left with Tab
        void Type(TextBox box, string text)
        {
            box.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, null, box) { RoutedEvent = Keyboard.GotKeyboardFocusEvent });
            box.Text = text;
            box.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, box, null) { RoutedEvent = Keyboard.LostKeyboardFocusEvent });
        }

        // Pictures instead of words (the owner, 23.12.2026): every section and command has one, the name is in the tooltip
        var items = ControlBar.Sections(EditorMode.Design).Concat(ControlBar.Sections(EditorMode.Logic)).Concat(window.MainMenu.All().Select(item => item.Command.Id)
            .Where(id => !id.StartsWith("Recent:", StringComparison.Ordinal)).Select(id => ControlBar.CommandPrefix + id)).ToList();
        var bare = items.Where(id => window.TryFindResource(window.IconOf(id)) is not Geometry).ToList();
        Check(items.Count > 60 && bare.Count == 0, "control panel: every item has a picture" + string.Concat(bare.Select(id => " " + id)));

        // It follows the selection
        Check(strip.IsVisible && Math.Abs(strip.ActualHeight - 44) < 0.5 && !Part<StackPanel>("ControlWho").IsVisible && Shown() == "screen" && !Inside<TextBlock>(window.BarContent("screen")).Any() &&
            Inside<Button>(window.BarContent("screen")).Count() == 1 && Field("screen", "background").IsVisible, "control panel: nothing selected, only the screen's background, no name and no page buttons");
        Check(Math.Abs(window.BarContent("screen").TranslatePoint(new Point(), strip).X - 11) < 0.5, "control panel: with no name the first section stands at the left edge");
        w.Select("mute");
        Check(!Part<StackPanel>("ControlWho").IsVisible && Math.Abs(window.BarContent("state").TranslatePoint(new Point(), strip).X - 11) < 0.5 && Shown() == "state text font toscreen geometry id order" && Field("geometry", "X").Text == "112" && Field("id", "controlId").Text == "8101" &&
            Field("state", "states.normal.fill").Text == "284266" && Field("text", "states.normal.text").Text == "Mute", "control panel: a button, its state, text, place and ID");
        w.Select("volume");
        Check(Field("fill", "native.trackColor").Text == "455872" && Field("range", "max").Text == "100" && Shown() == "fill radius range toscreen geometry id order", "control panel: a slider's colours and range");
        w.Select("card");
        Check(Field("fill", "fillColor").Text == "1D2D45" && string.Join(" ", Inside<TextBox>(window.BarContent("fill")).Where(box => box.IsVisible).Select(box => box.Tag)) ==
            "fillColor native.strokeColor native.thickness", "control panel: a shape after a slider shows only its own colours, the stroke with its width");
        Type(Field("fill", "native.thickness"), "3");
        Check(w.Layer("card")!.Data["native"]!["thickness"]!.GetValue<int>() == 3 && w.Undo() && !w.CanUndo, "control panel: a stroke gets its width");
        w.SelectMany(["mute", "volume"]);
        Check(Field("geometry", "X").Text == "—" && Shown() == "align toscreen gap same geometry order", "control panel: several layers of different types");

        // It edits as the right card does
        w.Select("mute");
        Type(Field("geometry", "X"), "120");
        Check(w.RectOf("mute").X == 120 && window.InspectorSections[0].Rows[0] is FieldPair { LeftValue: "120" } && w.Undo() && !w.CanUndo && Field("geometry", "X").Text == "112", "control panel: X typed, the right card follows, one undo step");
        Click(Named("state", "Button state: Pressed"));
        Type(Field("text", "states.pressed.text"), "Hold");
        Type(Field("state", "states.pressed.fill"), "00aa55");
        Check(w.Layer("mute")!.Data["states"]!["pressed"]!["text"]!.GetValue<string>() == "Hold" && Field("state", "states.pressed.fill").Text.EndsWith("00AA55", StringComparison.OrdinalIgnoreCase) &&
            w.Layer("mute")!.Data["states"]!["normal"]!["text"]!.GetValue<string>() == "Mute", "control panel: the chosen state gets the text and the colour");
        window.SetOnBar("states.pressed.fill", "#9E223D");
        Check(Field("state", "states.pressed.fill").Text == "9E223D", "control panel: a colour of the project");
        Click(Named("state", "Button state: Normal"));
        while (w.Undo()) { }

        // The project's colours under a swatch: Esc is theirs first, another kind of layer puts them away
        Open(Named("state", "Normal"));
        Check(window.BarColors.IsOpen && window.CustomizeKey(Key.Escape, ModifierKeys.None) && !window.BarColors.IsOpen && w.Selection == "mute" &&
            !window.CustomizeKey(Key.Escape, ModifierKeys.None), "control panel: Esc closes the colours and keeps the selection");
        Open(Named("state", "Normal"));
        bool colors = window.BarColors.IsOpen;
        w.Select("card");
        Settle();
        Check(colors && !window.BarColors.IsOpen, "control panel: the colours go with the layer they were for");
        w.SelectMany(["mute", "title"]);
        Type(Field("font", "font.size"), "18");
        Check(w.SelectedLayers.All(layer => layer.Data["font"]!["size"]!.GetValue<int>() == 18) && w.Undo() && !w.CanUndo, "control panel: one font size for a button and a label, one undo step");
        Type(Field("geometry", "Y"), "300");
        Check(w.RectOf("mute").Y == 300 && w.RectOf("title").Y == 300 && Field("geometry", "Y").Text == "300" && w.Undo(), "control panel: one Y for several layers");
        w.SelectMany(["volume", "mute"]);
        Check(((string)Named("same", "Width").ToolTip).Contains("Volume", StringComparison.Ordinal), "control panel: the same size names the layer it goes by");
        Click(Named("same", "Width"));
        Check(w.RectOf("mute").Width == 440 && Field("geometry", "W").Text == "440" && w.Undo() && !w.CanUndo, "control panel: = W gives the width of the first layer");
        w.SelectMany(["title", "mute", "volume"]);
        Type(Field("gap", "gapX"), "10");
        Check(w.SelectionGap(LayerAxis.Horizontal) == 10 && w.Undo(), "control panel: the gap in pixels");

        // 05-057: GUI Designer's buttons side by side. By the selection, by the screen as one group, the gaps
        Check(string.Join(" ", new[] { "align", "toscreen", "gap" }.Select(item => Inside<Button>(window.BarContent(item)).Count())) == "6 6 8", "control panel: six buttons by the selection, six by the screen, four for the gaps each way");
        w.SelectMany(["mute", "volume"]);
        Click(Named("align", "Align left"));
        Check(w.RectOf("volume").X == 112 && w.Undo(), "control panel: align by the selection");
        Click(Named("toscreen", "To the right"));
        Check(w.RectOf("mute").X == 622 && w.RectOf("volume").X == 840 && w.Undo() && !w.CanUndo, "control panel: to the screen, the group keeps its places");
        window.EditKey(Key.A, ModifierKeys.Alt);
        Check(w.RectOf("volume").X == 112 && w.Undo(), "control panel: the keys go by the selection");
        Check(!Named("gap", "Equal horizontal").IsEnabled && !Named("gap", "Decrease vertical").IsEnabled && !Named("gap", "Remove vertical").IsEnabled, "control panel: two layers have nothing to share out, overlapping ones come no closer");
        Click(Named("gap", "Increase horizontal"));
        Click(Named("gap", "Increase horizontal"));
        Check(w.RectOf("volume").X == 332 && w.RectOf("mute").X == 112 && Field("gap", "gapX").Text == "48" && w.Undo() && !w.CanUndo, "control panel: + makes the gap larger, the field beside it follows");
        Click(Named("gap", "Decrease horizontal"));
        Check(w.RectOf("volume").X == 329 && w.Undo(), "control panel: − makes the gap smaller");
        Click(Named("gap", "Remove horizontal"));
        Check(w.RectOf("volume").X == 284 && !Named("gap", "Remove horizontal").IsEnabled && !Named("gap", "Decrease horizontal").IsEnabled && w.Undo() && !w.CanUndo, "control panel: × leaves no gap and has nothing more to do");
        w.Select("mute");
        Click(Named("toscreen", "To the vertical center"));
        Check(w.RectOf("mute").Y == 367 && w.Undo(), "control panel: one layer goes by the screen");
        Check(saved.ControlBar.Count == 0 && w.Document.Serialize() == untouched, "control panel: the usual set is not written to the settings");

        // Narrow: the least needed stand behind "…", all of them are there
        w.Select("mute");
        Settle();
        var (all, wide) = (Shown(), window.BarHeld.Count);
        Width(960);
        Check(window.BarHeld.Count > wide && Shown() == all && Part<Button>("ControlMore").IsVisible && window.BarHeld.Contains("order") && window.BarShown.Contains("state") &&
            Part<StackPanel>("ControlItems").DesiredSize.Width <= Part<Grid>("ControlRoom").ActualWidth + 0.5, "control panel: in a narrow window the least needed goes behind …");
        Open(Part<Button>("ControlMore"));
        Check(Part<Popup>("ControlRest").IsOpen && window.CustomizeKey(Key.Escape, ModifierKeys.None) && !Part<Popup>("ControlRest").IsOpen && w.Selection == "mute", "control panel: … opens, Esc closes it and keeps the selection");
        // A 1920-pixel screen at 135 %, both side panels docked
        Width(1418);
        Check(window.BarShown.Contains("toscreen"), "control panel: one layer, aligning it to the screen stays on the row: " + string.Join(" ", window.BarShown));
        w.SelectMany(["mute", "volume"]);
        Settle();
        Check(new[] { "align", "toscreen", "gap" }.All(window.BarShown.Contains), "control panel: several layers, all of the arranging stays on the row: " + string.Join(" ", window.BarShown));
        w.SelectMany(["mute", "title"]);
        Settle();
        Check(window.BarHeld.Contains("font") && window.BarShown[0] == "align" && !((FrameworkElement)window.BarContent("align").Parent).Children().OfType<Border>().First().IsVisible,
            "control panel: no line before the first section when the one before it is behind …");
        w.Select("mute");
        Width(1600);
        Check(window.BarHeld.Count == wide && Shown() == all && Part<Button>("ControlMore").IsVisible == wide > 0, "control panel: with the room back they return to the row");

        // Arranging it
        Check(window.CommandOf("CustomizeBar").Run() && window.Customizing && chips.Children.Count == 14 && !Part<StackPanel>("ControlItems").IsVisible, "customize: every section of the mode, suiting the selection or not");
        Settle();
        Point Middle(int chip, double part) => ((Button)chips.Children[chip]).TranslatePoint(new Point(((Button)chips.Children[chip]).ActualWidth * part, 14), chips);
        Check(window.BarIndexAt(Middle(0, 0.2)) == 0 && window.BarIndexAt(Middle(0, 0.8)) == 1 && window.BarIndexAt(Middle(13, 0.8)) == 14 && window.BarIndexAt(Middle(5, 0.3)) == 5, "customize: an item lands before the chip whose left half it is over");
        window.PlaceOnBar("geometry", 0);
        window.TakeOffBar("order");
        window.PlaceOnBar("command:Undo", 1);
        window.PlaceOnBar("command:ExportCommand", 2);
        string Chips() => string.Join(" ", chips.Children.OfType<Button>().Select(chip => (string)chip.DataContext));
        Check(Chips() == "geometry command:Undo command:ExportCommand screen state fill text font radius range align toscreen gap same id" &&
            AppSettings.Load(AppSettings.DefaultPath).ControlBar["Design"].SequenceEqual(Chips().Split(' ')), "customize: placed, taken off, a command added, saved at once");
        var search = Part<TextBox>("CustomizeSearch");
        int full = list.Children.OfType<Button>().Count();
        search.Text = "dotted";
        var grid = list.Children.OfType<Button>().Single();
        Click(grid);
        Check(full > 60 && Chips().EndsWith("command:DottedGrid", StringComparison.Ordinal) && Equals(list.Children.OfType<Button>().Single().Tag, "on"), "customize: a command found by its word, a click adds it");
        search.Text = "no such thing";
        Check(!list.Children.OfType<Button>().Any() && list.Children.Count == 1, "customize: nothing found is said");
        search.Text = "";
        Button Line(string id) => list.Children.OfType<Button>().First(line => Equals(line.DataContext, id));
        string? Focused() => (FocusManager.GetFocusedElement(window) as Button)?.DataContext as string;
        Line("font").Focus();
        Click(Line("font"));
        bool off = Focused() == "font" && !Chips().Contains("font", StringComparison.Ordinal);
        Click(Line("font"));
        Check(off && Focused() == "font" && Chips().EndsWith("command:DottedGrid font", StringComparison.Ordinal), "customize: a line switched off and on keeps the keyboard");
        window.PlaceOnBar("font", 7);
        search.Focus();
        var stops = new List<string>();
        for (int i = 0; i < 3; i++)
        {
            ((UIElement)FocusManager.GetFocusedElement(window)).MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
            stops.Add(FocusManager.GetFocusedElement(window) is Button { DataContext: string } line && line.Parent == list ? "list" : (FocusManager.GetFocusedElement(window) as FrameworkElement)?.Name ?? "");
        }
        Check(string.Join(" ", stops) == "list CustomizeReset CustomizeDone", "customize: Tab goes from the search to the list, the reset and Done: " + string.Join(" ", stops));
        Click((Button)chips.Children[^1]);
        Check(!Chips().Contains("DottedGrid", StringComparison.Ordinal), "customize: a click on an item takes it off");
        Check(window.CustomizeKey(Key.Escape, ModifierKeys.None) && !window.Customizing && w.Selection == "mute" && Shown() == "geometry command:Undo command:ExportCommand state text font toscreen id", "customize: Esc closes it, the panel has the new order");
        Check(!((Button)window.BarContent("command:Undo").Children()[0]).IsEnabled, "control panel: a command that cannot run is dimmed");
        w.Nudge(1, 0);
        Click((Button)window.BarContent("command:Undo").Children()[0]);
        Check(w.Document.Serialize() == untouched && Field("geometry", "X").Text == "112", "control panel: a command runs from it");

        // Logic has its own
        w.SetMode(EditorMode.Logic);
        Check(Shown() == "behavior connect ids" && Named("ids", "Copy Control ID").Content is "Control ID 8101", "control panel: Logic keeps its own set");
        window.Customize(true);
        window.PlaceOnBar("ids", 0);
        Click(Part<Button>("CustomizeReset"));
        Check(Chips() == "behavior connect ids" && !saved.ControlBar.ContainsKey("Logic") && saved.ControlBar.ContainsKey("Design"), "customize: a reset is for this mode only");
        foreach (string item in new[] { "behavior", "connect", "ids" }) window.TakeOffBar(item);
        window.Customize(false);
        Settle();
        Check(Shown() == "" && Part<TextBlock>("ControlEmpty").IsVisible && strip.IsVisible, "customize: an empty panel says what to do");
        w.SetMode(EditorMode.Design);

        // Hidden, with the canvas alone, in Try
        var space = Part<FrameworkElement>("Workspace");
        double room = space.ActualHeight;
        window.CommandOf("ControlBar").Run();
        Settle();
        Check(!strip.IsVisible && space.ActualHeight > room + 40 && AppSettings.Load(AppSettings.DefaultPath).ControlBarHidden, "control panel: hidden, the canvas takes its place");
        window.CommandOf("CustomizeBar").Run();
        Check(strip.IsVisible && window.Customizing && !saved.ControlBarHidden, "customize: brings a hidden panel back");

        // 05-051: closed and brought back with the mouse alone
        Button close = Part<Button>("ControlClose"), back = Part<Button>("ControlBack");
        Check(close.IsVisible && !back.IsVisible, "control panel: open it has a button to close it, the top bar has none");
        Click(close);
        Check(!strip.IsVisible && !window.Customizing && back.IsVisible && space.ActualHeight > room + 40 && AppSettings.Load(AppSettings.DefaultPath).ControlBarHidden, "control panel: closed, also while it is arranged, the button to bring it back is in the top bar");
        window.EditKey(Key.OemPipe, ModifierKeys.Control);
        Settle();
        Check(back.IsVisible && !strip.IsVisible, "control panel: closed, the way back stays with the canvas alone");
        Click(back);
        Check(strip.IsVisible && !back.IsVisible && Part<Card>("LeftPanel").IsVisible && !AppSettings.Load(AppSettings.DefaultPath).ControlBarHidden, "control panel: back, and the other panels with it");
        Click(close);
        window.CommandOf("TryCommand").Run();
        Settle();
        Check(!back.IsVisible && !strip.IsVisible, "control panel: closed, Try does not offer it");
        window.CommandOf("TryCommand").Run();
        Settle();
        Check(back.IsVisible, "control panel: after Try the way back is there again");
        window.ResetBars();
        Settle();
        Check(strip.IsVisible && !back.IsVisible, "control panel: Reset panels brings it back too");
        window.Customize(true);
        window.EditKey(Key.OemPipe, ModifierKeys.Control);
        Check(!strip.IsVisible && !window.Customizing, "control panel: away with the canvas alone");
        window.EditKey(Key.OemPipe, ModifierKeys.Control);
        window.CommandOf("TryCommand").Run();
        Settle();
        Check(strip.IsVisible && Shown() == "" && Part<StackPanel>("ControlWho").IsVisible && Who() == "Home | Page" && !Part<Button>("CustomizeButton").IsVisible && !close.IsVisible && !window.CommandOf("CustomizeBar").Can, "control panel: in Try only the screen's name");
        window.CommandOf("TryCommand").Run();

        // The words
        Loc.Instance.Language = "ru";
        w.Select("mute");
        Settle();
        Check(Who() == "Home | Страница" && Named("state", "Состояние кнопки").IsVisible && ControlBar.Sections(EditorMode.Design).Concat(ControlBar.Sections(EditorMode.Logic)).All(id => Loc.Complete("Bar." + id)), "control panel: in Russian");
        Loc.Instance.Language = "en";
        window.Customize(true);
        Click(Part<Button>("CustomizeReset"));
        window.Customize(false);
        saved.ControlBar.Clear();
        window.Close();
    }

    private static UIElement[] Children(this FrameworkElement content) => [.. ((StackPanel)content).Children.Cast<UIElement>()];

    // Pictures to look at, not a check: "--shots folder"
    static void ShootControlBar(string dir, string to)
    {
        Directory.CreateDirectory(to);
        var saved = AppSettings.Current;
        foreach (string theme in Theme.Names)
        foreach (string language in new[] { "ru", "en" })
        {
            saved.Theme = theme;
            Theme.Apply(theme);
            saved.Language = Loc.Instance.Language = language;
            saved.ControlBar.Clear();
            var window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false, Width = 1500, Height = 860 };
            window.Show();
            var w = window.Session;
            void Shot(string name)
            {
                window.UpdateLayout();
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                var root = (FrameworkElement)window.FindName("TopRoot");
                var image = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                image.Render(root);
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(image));
                using var stream = File.Create(Path.Combine(to, $"{(theme == Theme.Default ? "" : theme + "-")}{language}-{name}.png"));
                png.Save(stream);
            }
            w.Select(null); Shot("1-screen");
            var layers = w.Screen(w.ActiveScreen).Layers;
            foreach (var kind in layers.DistinctBy(layer => layer.Kind)) { w.Select(kind.Key); Shot("2-" + kind.Kind); }
            w.SelectAll(); Shot("3-many");
            window.Width = 960; Shot("4-narrow"); window.Width = 1500;
            window.Customize(true); Shot("5-customize"); window.Customize(false);
            w.SetMode(EditorMode.Logic); w.Select(layers.First(layer => layer.Kind == "button").Key); Shot("6-logic");
            w.Select(null); Shot("7-logic-screen");
            foreach (string bar in new[] { "LayersBar", "InspectorBar" }) window.CommandOf(bar).Run();
            Shot("8-folded");
            window.ResetBars();
            ((System.Windows.Controls.Button)window.FindName("SettingsButton")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            ((UIElement)window.FindName("SettingsLayer")).BeginAnimation(UIElement.OpacityProperty, null);  // not halfway in
            Shot("9-settings");
            window.ShowSettings(false);
            window.Close();
            window = new EditorWindow(null) { ShowActivated = false, ShowInTaskbar = false, Width = 1500, Height = 860 };
            window.Show();
            Shot("10-start");
            window.Close();
        }
        saved.Theme = Theme.Default;
        Theme.Apply(Theme.Default);
    }
}
