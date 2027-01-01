using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;
using Editor.Windows;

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
        T Part<T>(string name) => (T)(window.FindName(name) ?? window.ControlPanel.FindName(name) ?? window.InspectorPanel.FindName(name));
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
        TextBox Field(string item, string path) => Inside<TextBox>(window.ControlPanel.BarContent(item)).Where(box => Equals(box.Tag, path)).OrderByDescending(box => box.IsVisible).First();
        Button Named(string item, string tip) => Inside<Button>(window.ControlPanel.BarContent(item)).First(button => ((string)button.ToolTip).StartsWith(tip, StringComparison.Ordinal));
        string Who() => $"{Part<TextBlock>("ControlName").Text} | {Part<TextBlock>("ControlKindText").Text}";
        string Shown() => string.Join(" ", window.ControlPanel.BarNow);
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

        string Kinds() => string.Join(" ", Inside<TextBlock>(window.ControlPanel.BarContent("kinds")).Where(word => word.IsVisible).Select(word => word.Text));

        // It follows the selection
        Check(strip.IsVisible && Math.Abs(strip.ActualHeight - 44) < 0.5 && !Part<StackPanel>("ControlWho").IsVisible && Shown() == "kinds" && !Inside<TextBox>(window.ControlPanel.BarContent("kinds")).Any() &&
            Kinds() == "Select All 4 Buttons 1 Labels 1 Shapes 1 Sliders 1", "control panel: nothing selected, the layers of the screen by type: " + Kinds());
        Check(Math.Abs(window.ControlPanel.BarContent("kinds").TranslatePoint(new Point(), strip).X - 11) < 0.5, "control panel: with no name the first section stands at the left edge");
        w.Select("mute");
        Check(!Part<StackPanel>("ControlWho").IsVisible && Math.Abs(window.ControlPanel.BarContent("similar").TranslatePoint(new Point(), strip).X - 11) < 0.5 && Shown() == "similar font toscreen order" &&
            Field("font", "font.size").Text == "24", "control panel: a button, its font size; its place, size, ID and states are on the right card");
        w.Select("volume");
        Check(Field("fill", "native.trackColor").Text == "455872" && Field("range", "max").Text == "100" && Shown() == "similar fill radius range toscreen order", "control panel: a slider's colours and range");
        w.Select("card");
        Check(Field("fill", "fillColor").Text == "1D2D45" && string.Join(" ", Inside<TextBox>(window.ControlPanel.BarContent("fill")).Where(box => box.IsVisible).Select(box => box.Tag)) ==
            "fillColor native.strokeColor native.thickness", "control panel: a shape after a slider shows only its own colours, the stroke with its width");
        Type(Field("fill", "native.thickness"), "3");
        Check(w.Layer("card")!.Data["native"]!["thickness"]!.GetValue<int>() == 3 && w.Undo() && !w.CanUndo, "control panel: a stroke gets its width");
        w.SelectMany(["mute", "volume"]);
        Check(Shown() == "similar align toscreen gap same order", "control panel: several layers of different types");

        // 05-063: a click selects all of a type; the words leave a narrow panel, the numbers stay
        w.Select(null);
        Settle();
        Button buttons = Named("kinds", "Select by type: Buttons");
        Check((string)buttons.ToolTip == "Select by type: Buttons · 1 · Home", "control panel: the type says its screen");
        Click(buttons);
        Check(w.Selected.SequenceEqual(["mute"]) && Shown().StartsWith("similar font ", StringComparison.Ordinal), "control panel: a click on a type selects it, the panel shows what it has");
        w.Select(null);
        Click(Named("kinds", "Select by type: All"));
        Check(w.Selected.Count == 4, "control panel: all layers of the screen");
        w.Select(null);
        Width(960);
        Check(Kinds() == "4 1 1 1 1" && window.ControlPanel.BarShown.Contains("kinds") && !Part<Button>("ControlMore").IsVisible, "control panel: types in a narrow window, pictures and numbers: " + Kinds());
        Width(1600);
        Check(Kinds().StartsWith("Select All 4", StringComparison.Ordinal), "control panel: with the room back the words return");
        w.AddScreen(false);
        Settle();
        Check(Kinds() == "No layers on this screen yet" && !Inside<Button>(window.ControlPanel.BarContent("kinds")).Any(button => button.IsVisible), "control panel: an empty screen says so: " + Kinds());
        w.AddLayer("label", new PixelRect(10, 10, 100, 40));
        w.Select(null);
        Settle();
        Check(Kinds() == "Select Labels 1", "control panel: a single type is not repeated as All: " + Kinds());
        while (w.Undo()) { }

        // 05-068: one button, then all that look like it
        w.ShowScreen("home");
        w.Select("mute");
        Settle();
        Button Similar() => Inside<Button>(window.ControlPanel.BarContent("similar")).Single();
        string Words() => string.Join(" ", Inside<TextBlock>(window.ControlPanel.BarContent("similar")).Where(word => word.IsVisible).Select(word => word.Text));
        Check(!Similar().IsEnabled && Words() == "" && (string)Similar().ToolTip == "Select similar layers · nothing else on this screen looks the same" && !window.CommandOf("SelectSimilar").Can, "control panel: the only button of its look, the tool is dimmed and says why: " + Similar().ToolTip);
        w.DuplicateSelection();
        string pal = w.Selection!;
        w.Select("mute");
        Settle();
        Check(Similar().IsEnabled && Words() == "2" && (string)Similar().ToolTip == "Select similar layers · 2 · Home", "control panel: how many look alike: " + Similar().ToolTip);
        Click(Similar());
        Check(w.Selected.Count == 2 && w.IsSelected(pal) && w.Selection == "mute" && !Similar().IsEnabled && Words() == "" && Shown().StartsWith("similar font align", StringComparison.Ordinal), "control panel: a click selects them, the panel arranges them");
        w.EditProperty(pal, "states.normal.fill", "#112233");
        w.Select("mute");
        Settle();
        Check(!Similar().IsEnabled, "control panel: painted otherwise it is not alike any more");
        while (w.Undo()) { }

        // The project's colours for the screen's background are on the right card, and for a layer too
        w.ShowScreen("home");
        w.Select(null);
        Settle();
        static IEnumerable<T> Seen<T>(DependencyObject at) where T : DependencyObject => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(at))
            .Select(i => VisualTreeHelper.GetChild(at, i)).SelectMany(child => Seen<T>(child).Concat(child is T found ? [found] : []));
        Button OnRight(string property) => Seen<Button>(Part<Card>("RightPanel")).First(button => button.IsVisible && button.DataContext is Swatch swatch && swatch.Property == property);
        Open(OnRight("background"));
        var offered = Seen<Button>(window.ControlPanel.BarColors.Child).ToList();
        Check(window.ControlPanel.BarColors.IsOpen && offered.Count > 3, "right panel: a swatch opens the project's colours");
        string hex = (string)offered[3].ToolTip;
        Click(offered[3]);
        Check(!window.ControlPanel.BarColors.IsOpen && string.Equals(w.Screen("home").Background, hex, StringComparison.OrdinalIgnoreCase) && w.Undo() && !w.CanUndo, "right panel: the screen gets a colour of the project, one undo step");
        w.Select("mute");
        Settle();
        Open(OnRight("states.normal.textColor"));
        var root = Part<FrameworkElement>("TopRoot");
        double ends = OnRight("states.normal.textColor").TranslatePoint(new Point(), root).X + window.ControlPanel.BarColors.HorizontalOffset + window.ControlPanel.BarColors.Child.DesiredSize.Width;
        Check(window.ControlPanel.BarColors.IsOpen && ends <= root.ActualWidth - 7, "right panel: the colours of a layer end inside the window");
        window.ControlPanel.BarColors.IsOpen = false;
        Check(w.Document.Serialize() == untouched, "right panel: opening the colours changes nothing");

        // The states of several buttons stand on the right card, each with its colours; a dash where the buttons differ
        w.Select("mute");
        w.DuplicateSelection();
        string twin = w.Selection!;
        w.EditProperty(twin, "states.feedback.fill", "#112233");
        w.SelectMany(["mute", twin]);
        Settle();
        ColorRow[] States() => [.. window.InspectorPanel.Sections.Single(section => section.Key == "States").Rows.Cast<ColorRow>()];
        string Said() => string.Join(" ", States().Select(row => $"{row.Label} {row.First.Hex}/{row.Second!.Hex}"));
        Check(Said() == "Normal 284266/F7FAFF Feedback —/F7FAFF Pressed 3B5780/F7FAFF", "right panel: the states of several buttons, a dash where they differ: " + Said());
        TextBox StateField(string path) => Seen<TextBox>(Part<Card>("RightPanel")).First(box => box.IsVisible && Equals(box.Tag, path));
        string mixed = w.Document.Serialize();
        Type(StateField("states.feedback.fill"), "—");
        Check(w.Document.Serialize() == mixed, "right panel: a dash left as it was changes nothing");
        Type(StateField("states.feedback.fill"), "00aa55");
        Check(w.SelectedLayers.All(layer => layer.Data["states"]!["feedback"]!["fill"]!.GetValue<string>() == "#00AA55") && Said().Contains("Feedback 00AA55/", StringComparison.Ordinal) &&
            w.Undo() && w.Document.Serialize() == mixed, "right panel: a state's colour goes to every button, one undo step");
        Open(OnRight("states.pressed.fill"));
        hex = (string)Seen<Button>(window.ControlPanel.BarColors.Child).First().ToolTip;
        Click(Seen<Button>(window.ControlPanel.BarColors.Child).First());
        Check(w.SelectedLayers.All(layer => string.Equals(layer.Data["states"]!["pressed"]!["fill"]!.GetValue<string>(), hex, StringComparison.OrdinalIgnoreCase)), "right panel: a colour of the project for a state of every button");
        while (w.Undo()) { }

        // 05-079: the name of a state shows the buttons in it on the canvas, and so does a field or a swatch of the state
        w.Select("mute");
        Settle();
        string Marked() => string.Join(" ", OwnStates().Where(row => row.Shown).Select(row => row.State));
        ColorRow[] OwnStates() => [.. window.InspectorPanel.Sections.Single(section => section.Key == "States").Rows.OfType<ColorRow>()];
        Button StateName(string role) => Seen<Button>(Part<Card>("RightPanel")).First(button => button.IsVisible && button.DataContext is ColorRow row && row.State == role && button.Content is string);
        Check(Marked() == "normal" && new[] { "normal", "feedback", "pressed" }.All(role => ((string)StateName(role).ToolTip).StartsWith($"{StateName(role).Content} · ", StringComparison.Ordinal)) &&
            Tips().Distinct().Count() == 3, "right panel: the states of a button are named, each with its own tip, Normal is shown");
        IEnumerable<string> Tips() => OwnStates().Select(row => row.StateTip!);
        Click(StateName("feedback"));
        Check(w.ShownState == "feedback" && Marked() == "feedback" && !w.CanUndo && w.Document.Serialize() == untouched, "right panel: a click on Feedback shows it and edits nothing");
        // Entering a field must not touch what is typed there: the panel is not renewed
        var ink = StateField("states.pressed.textColor");
        ink.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, null, ink) { RoutedEvent = Keyboard.GotKeyboardFocusEvent });
        ink.Text = "12";
        Settle();
        Check(Marked() == "pressed" && ink.Text == "12" && ReferenceEquals(StateField("states.pressed.textColor"), ink), "right panel: a field shows its state, the typing goes on");
        ink.Text = "F7FAFF";
        ink.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, ink, null) { RoutedEvent = Keyboard.LostKeyboardFocusEvent });
        Type(StateField("states.feedback.text"), "Quiet");
        Check(Marked() == "feedback" && w.Layer("mute")!.Data["states"]!["feedback"]!["text"]!.GetValue<string>() == "Quiet" && w.Undo() && Marked() == "feedback", "right panel: the text of Feedback is edited while it is shown, undo keeps it");
        Open(OnRight("states.pressed.fill"));
        bool opened = window.ControlPanel.BarColors.IsOpen;
        window.ControlPanel.BarColors.IsOpen = false;
        Check(opened && Marked() == "pressed", "right panel: the colours of Pressed open with Pressed shown");
        Click(StateName("normal"));
        Check(Marked() == "normal", "right panel: Normal brings the usual look back");
        Click(StateName("feedback"));
        w.Select("volume");
        w.Select("mute");
        Settle();
        Check(Marked() == "normal" && !w.CanUndo && w.Document.Serialize() == untouched, "right panel: another selection brings Normal back");

        w.SelectMany(["mute", "title"]);
        Check(window.InspectorPanel.Sections.All(section => section.Key != "States") && w.Document.Serialize() == untouched, "right panel: a button and a label have no states in common");

        // 05-068: the place and the size are not here at first; the user may put them back from the list
        w.Select("mute");
        window.PlaceOnBar("geometry", 11);
        Settle();
        Check(Shown() == "similar font toscreen geometry order" && saved.ControlBar["Design"].SequenceEqual(ControlBar.Sections(EditorMode.Design)) && Field("geometry", "X").Text == "112",
            "control panel: the place and the size put there by the user");
        w.SelectMany(["mute", "volume"]);
        Check(Field("geometry", "X").Text == "—", "control panel: a dash where several layers differ");

        // It edits as the right card does
        w.Select("mute");
        Type(Field("geometry", "X"), "120");
        Check(w.RectOf("mute").X == 120 && window.InspectorPanel.Sections[0].Rows[0] is FieldPair { LeftValue: "120" } && w.Undo() && !w.CanUndo && Field("geometry", "X").Text == "112", "control panel: X typed, the right card follows, one undo step");
        w.Select("title");
        Type(Field("text", "text"), "Sound");
        window.ControlPanel.SetOnBar("textColor", "#9E223D");
        Check(w.Layer("title")!.Data["text"]!.GetValue<string>() == "Sound" && Field("fill", "textColor").Text == "9E223D", "control panel: a label's text and a colour of the project");
        while (w.Undo()) { }

        // The project's colours under a swatch: Esc is theirs first, another kind of layer puts them away
        Button Ink() => Inside<Button>(window.ControlPanel.BarContent("fill")).First(button => button.IsVisible);
        Open(Ink());
        Check(window.ControlPanel.BarColors.IsOpen && window.CustomizeKey(Key.Escape, ModifierKeys.None) && !window.ControlPanel.BarColors.IsOpen && w.Selection == "title" &&
            !window.CustomizeKey(Key.Escape, ModifierKeys.None), "control panel: Esc closes the colours and keeps the selection");
        Open(Ink());
        bool colors = window.ControlPanel.BarColors.IsOpen;
        w.Select("card");
        Settle();
        Check(colors && !window.ControlPanel.BarColors.IsOpen, "control panel: the colours go with the layer they were for");
        w.SelectMany(["mute", "title"]);
        Type(Field("font", "font.size"), "18");
        Check(w.SelectedLayers.All(layer => layer.Data["font"]!["size"]!.GetValue<int>() == 18) && w.Undo() && !w.CanUndo, "control panel: one font size for a button and a label, one undo step");
        Type(Field("geometry", "Y"), "300");
        Check(w.RectOf("mute").Y == 300 && w.RectOf("title").Y == 300 && Field("geometry", "Y").Text == "300" && w.Undo(), "control panel: one Y for several layers");
        w.Select(null);  // Mute was among those selected and would stay the first (05-136)
        w.SelectMany(["volume", "mute"]);
        Check(((string)Named("same", "Width").ToolTip).Contains("Volume", StringComparison.Ordinal), "control panel: the same size names the layer it goes by");
        Click(Named("same", "Width"));
        Check(w.RectOf("mute").Width == 440 && Field("geometry", "W").Text == "440" && w.Undo() && !w.CanUndo, "control panel: = W gives the width of the first layer");
        // 05-136: the key object stands before the buttons of alignment, its size is the one taken
        Button KeyName() => Inside<Button>(window.ControlPanel.BarContent("align")).First();
        Settle();
        Check(KeyName().Visibility == Visibility.Collapsed, "control panel: no key object, no button for it");
        w.ToggleKeyObject("mute");
        Settle();
        Check(KeyName().Visibility == Visibility.Visible && ((string)KeyName().ToolTip).StartsWith("Key object: Mute.", StringComparison.Ordinal) && Inside<TextBlock>(KeyName()).Any(text => text.Text == "Mute"), "control panel: the key object is named");
        Check((string)Named("same", "Width").ToolTip == "Width as Mute", "control panel: the same size goes by the key object");
        Click(KeyName());
        Check(w.KeyObject is null && KeyName().Visibility == Visibility.Collapsed && !w.CanUndo, "control panel: a click on it releases it");
        w.SelectMany(["title", "mute", "volume"]);
        Type(Field("gap", "gapX"), "10");
        Check(w.SelectionGap(LayerAxis.Horizontal) == 10 && w.Undo(), "control panel: the gap in pixels");

        // 05-057: GUI Designer's buttons side by side. By the selection, by the screen as one group, the gaps
        Check(string.Join(" ", new[] { "align", "toscreen", "gap" }.Select(item => Inside<Button>(window.ControlPanel.BarContent(item)).Count(button => button.Visibility == Visibility.Visible))) == "6 6 8", "control panel: six buttons by the selection, six by the screen, four for the gaps each way");
        w.SelectMany(["mute", "volume"]);
        Click(Named("align", "Align left"));
        Check(w.RectOf("volume").X == 112 && w.Undo(), "control panel: align by the selection");
        Click(Named("toscreen", "To the right"));
        Check(w.RectOf("mute").X == 622 && w.RectOf("volume").X == 840 && w.Undo() && !w.CanUndo, "control panel: to the screen, the group keeps its places");
        window.EditKey(Key.A, ModifierKeys.Alt);
        Check(w.RectOf("volume").X == 112 && w.Undo(), "control panel: the keys go by the selection");
        Check(!Named("gap", "Equal horizontal").IsEnabled && !Named("gap", "Decrease vertical").IsEnabled && !Named("gap", "Remove vertical").IsEnabled, "control panel: two layers have nothing to share out, overlapping ones come no closer");
        Click(Named("gap", "Increase horizontal"));
        Check(w.RectOf("volume").X == 331 && w.RectOf("mute").X == 112 && Field("gap", "gapX").Text == "47" && w.Undo() && !w.CanUndo, "control panel: + makes the gap larger, the field beside it follows");
        // How many steps two clicks are depends on the time between them: CoreTests/ControlBarTests.cs has the clock for it
        Click(Named("gap", "Increase horizontal"));
        Click(Named("gap", "Increase horizontal"));
        Check(w.RectOf("volume").X == 332 && Field("gap", "gapX").Text == "48", "control panel: + once more goes on from there");
        while (w.CanUndo) w.Undo();
        Check(w.RectOf("volume").X == 330, "control panel: and undo brings the gap back");
        Click(Named("gap", "Decrease horizontal"));
        Check(w.RectOf("volume").X == 329 && w.Undo(), "control panel: − makes the gap smaller");
        Click(Named("gap", "Remove horizontal"));
        Check(w.RectOf("volume").X == 284 && !Named("gap", "Remove horizontal").IsEnabled && !Named("gap", "Decrease horizontal").IsEnabled && w.Undo() && !w.CanUndo, "control panel: × leaves no gap and has nothing more to do");
        w.Select("mute");
        Click(Named("toscreen", "To the vertical center"));
        Check(w.RectOf("mute").Y == 367 && w.Undo(), "control panel: one layer goes by the screen");

        // Narrow: the least needed stand behind "…", all of them are there
        w.Select("mute");
        Settle();
        var (all, wide) = (Shown(), window.ControlPanel.BarHeld.Count);
        Width(960);
        Check(window.ControlPanel.BarHeld.Count > wide && Shown() == all && Part<Button>("ControlMore").IsVisible && window.ControlPanel.BarHeld.Contains("order") && window.ControlPanel.BarShown.Contains("toscreen") &&
            Part<StackPanel>("ControlItems").DesiredSize.Width <= Part<Grid>("ControlRoom").ActualWidth + 0.5, "control panel: in a narrow window the least needed goes behind …");
        Open(Part<Button>("ControlMore"));
        Check(Part<Popup>("ControlRest").IsOpen && window.CustomizeKey(Key.Escape, ModifierKeys.None) && !Part<Popup>("ControlRest").IsOpen && w.Selection == "mute", "control panel: … opens, Esc closes it and keeps the selection");
        // A 1920-pixel screen at 135 %, both side panels docked
        Width(1418);
        Check(window.ControlPanel.BarShown.Contains("toscreen"), "control panel: one layer, aligning it to the screen stays on the row: " + string.Join(" ", window.ControlPanel.BarShown));
        w.SelectMany(["mute", "volume"]);
        Settle();
        Check(new[] { "align", "toscreen", "gap" }.All(window.ControlPanel.BarShown.Contains), "control panel: several layers, all of the arranging stays on the row: " + string.Join(" ", window.ControlPanel.BarShown));
        w.SelectMany(["mute", "title"]);
        Settle();
        Check(window.ControlPanel.BarHeld.Contains("font") && window.ControlPanel.BarShown[0] == "align" && !((FrameworkElement)window.ControlPanel.BarContent("align").Parent).Children().OfType<Border>().First().IsVisible,
            "control panel: no line before the first section when the one before it is behind …");
        w.Select("mute");
        Width(1600);
        Check(window.ControlPanel.BarHeld.Count == wide && Shown() == all && Part<Button>("ControlMore").IsVisible == wide > 0, "control panel: with the room back they return to the row");
        // 05-019: another selection moves no item to another panel, it only shows and hides them
        var stand = ControlBar.Sections(EditorMode.Design).Select(id => (Id: id, View: (FrameworkElement)window.ControlPanel.BarContent(id))).Where(item => item.View?.Parent is not null).ToList();
        var parents = stand.Select(item => item.View.Parent).ToList();
        bool kept = stand.Count > 3, ordered = true, hidden = true;
        foreach (string[] keys in new[] { ["mute", "title"], ["volume"], [], ["mute", "volume", "title"], new[] { "mute" } })
        {
            w.SelectMany(keys);
            Settle();
            kept &= stand.Select(item => item.View.Parent).SequenceEqual(parents);
            var shown = window.ControlPanel.BarShown;
            var places = shown.Select(id => ((FrameworkElement)window.ControlPanel.BarContent(id)).TranslatePoint(new Point(), strip).X).ToList();
            ordered &= places.SequenceEqual(places.Order()) && places.Distinct().Count() == places.Count;
            hidden &= stand.All(item => item.View.IsVisible == shown.Contains(item.Id));
        }
        Check(kept && ordered && hidden, $"control panel: items stay in their panel from one selection to another, in order, the unsuitable ones hidden ({stand.Count}, {kept}, {ordered}, {hidden})");
        window.TakeOffBar("geometry");
        Settle();
        Check(Shown() == "similar font toscreen order", "control panel: taken off again");
        Check(saved.ControlBar.Count == 0 && w.Document.Serialize() == untouched, "control panel: the usual set is not written to the settings");

        // Arranging it
        Check(window.CommandOf("CustomizeBar").Run() && window.Customizing && chips.Children.Count == 12 && !Part<StackPanel>("ControlItems").IsVisible, "customize: every section that stands there, suiting the selection or not");
        Settle();
        Point Middle(int chip, double part) => ((Button)chips.Children[chip]).TranslatePoint(new Point(((Button)chips.Children[chip]).ActualWidth * part, 14), chips);
        Check(window.BarIndexAt(Middle(0, 0.2)) == 0 && window.BarIndexAt(Middle(0, 0.8)) == 1 && window.BarIndexAt(Middle(11, 0.8)) == 12 && window.BarIndexAt(Middle(5, 0.3)) == 5, "customize: an item lands before the chip whose left half it is over");
        window.PlaceOnBar("geometry", 0);
        window.TakeOffBar("order");
        window.PlaceOnBar("command:Undo", 1);
        window.PlaceOnBar("command:Redo", 2);
        string Chips() => string.Join(" ", chips.Children.OfType<Button>().Select(chip => (string)chip.DataContext));
        Check(Chips() == "geometry command:Undo command:Redo kinds similar fill text font radius range align toscreen gap same" &&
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
        Hold(window, Line("font"));
        Click(Line("font"));
        bool off = Focused() == "font" && !Chips().Contains("font", StringComparison.Ordinal);
        Click(Line("font"));
        Check(off && Focused() == "font" && Chips().EndsWith("command:DottedGrid font", StringComparison.Ordinal), "customize: a line switched off and on keeps the keyboard");
        window.PlaceOnBar("font", 8);
        Hold(window, search);
        var stops = new List<string>();
        for (int i = 0; i < 3; i++)
        {
            ((UIElement)FocusManager.GetFocusedElement(window)).MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
            stops.Add(FocusManager.GetFocusedElement(window) is Button { DataContext: string } line && line.Parent == list ? "list" : (FocusManager.GetFocusedElement(window) as FrameworkElement)?.Name ?? "");
        }
        Check(string.Join(" ", stops) == "list CustomizeReset CustomizeDone", "customize: Tab goes from the search to the list, the reset and Done: " + string.Join(" ", stops));
        Click((Button)chips.Children[^1]);
        Check(!Chips().Contains("DottedGrid", StringComparison.Ordinal), "customize: a click on an item takes it off");
        Check(window.CustomizeKey(Key.Escape, ModifierKeys.None) && !window.Customizing && w.Selection == "mute" && Shown() == "geometry command:Undo command:Redo similar font toscreen", "customize: Esc closes it, the panel has the new order");
        Check(!((Button)window.ControlPanel.BarContent("command:Undo").Children()[0]).IsEnabled, "control panel: a command that cannot run is dimmed");
        w.Nudge(1, 0);
        Click((Button)window.ControlPanel.BarContent("command:Undo").Children()[0]);
        Check(w.Document.Serialize() == untouched && Field("geometry", "X").Text == "112", "control panel: a command runs from it");

        // Logic has its own
        w.SetMode(EditorMode.Logic);
        Check(Shown() == "behavior connect", "control panel: Logic keeps its own set");
        window.Customize(true);
        window.PlaceOnBar("map", 0);
        Click(Part<Button>("CustomizeReset"));
        Check(Chips() == "behavior connect map" && !saved.ControlBar.ContainsKey("Logic") && saved.ControlBar.ContainsKey("Design"), "customize: a reset is for this mode only");
        foreach (string item in new[] { "behavior", "connect", "map" }) window.TakeOffBar(item);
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
        Check(Who() == "Home | Страница" && ((string)Field("font", "font.size").ToolTip) == "Кегль" && ControlBar.Sections(EditorMode.Design).Concat(ControlBar.Sections(EditorMode.Logic)).All(id => Loc.Complete("Bar." + id)) && ControlCatalog.All.All(kind => Loc.Complete("Kinds." + kind.Key)), "control panel: in Russian");
        Loc.Instance.Language = "en";
        window.Customize(true);
        Click(Part<Button>("CustomizeReset"));
        Check(Chips() == string.Join(" ", ControlBar.Usual(EditorMode.Design)) && !saved.ControlBar.ContainsKey("Design"), "customize: a reset brings the usual set, without the place, the size and the ID");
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
            void Shot(string name, FrameworkElement? of = null)
            {
                window.UpdateLayout();
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                var root = of ?? (FrameworkElement)window.FindName("TopRoot");
                var image = new RenderTargetBitmap((int)(root.ActualWidth + 2 * root.Margin.Left), (int)(root.ActualHeight + 2 * root.Margin.Top), 96, 96, PixelFormats.Pbgra32);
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
            window.ShowPalette(true); Shot("9-find");
            window.SearchCommand("a"); Shot("9-find-places"); window.ShowPalette(false);
            var map = new EditorWindow(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json")) { ShowActivated = false, ShowInTaskbar = false, Width = 1500, Height = 860 };
            map.Show();
            var screens = map.Session;
            var all = (FrameworkElement)map.FindName("TopRoot");
            screens.AddScreen(popup: false);
            screens.SetMode(EditorMode.Logic);
            map.CommandOf("ArrangeScreens").Run(); Shot("10-map", all);
            screens.Select("open-audio"); Shot("10-map-button", all);
            screens.SelectLink(screens.Document.Behavior!.Links[1].Key); Shot("10-map-link", all);
            screens.SetMode(EditorMode.Design);
            screens.Select("open-audio");
            map.CommandOf("DuplicateAction").Run();
            screens.SetMode(EditorMode.Logic);
            screens.SelectMany([.. screens.Screen("home").Layers.Where(layer => layer.Kind == "button").Select(layer => layer.Key)]); Shot("10-map-several", all);
            map.ShowPalette(true); map.SearchCommand("volume"); Shot("10-map-find", all); map.ShowPalette(false);
            while (screens.Undo()) { }  // with changes it would ask and wait
            map.Close();
            window.ShowAbout(true); ((UIElement)window.FindName("AboutLayer")).BeginAnimation(UIElement.OpacityProperty, null); Shot("9-about"); window.ShowAbout(false);
            window.CommandOf("SideTabs").Run(); Shot("8-tabs"); window.CommandOf("SideTabs").Run();
            foreach (string bar in new[] { "LayersBar", "InspectorBar" }) window.CommandOf(bar).Run();
            Shot("8-folded");
            window.ResetBars();
            ((System.Windows.Controls.Button)window.FindName("SettingsButton")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            ((UIElement)window.FindName("SettingsLayer")).BeginAnimation(UIElement.OpacityProperty, null);  // not halfway in
            Shot("9-settings");
            window.ShowSettings(false);
            window.OpenKeys();
            ((UIElement)window.FindName("SettingsLayer")).BeginAnimation(UIElement.OpacityProperty, null);
            window.RecordFor(window.KeyRows[1]);
            window.RecordKey(Key.G, ModifierKeys.None);
            window.RecordFor(window.KeyRows[2]);
            Shot("9-keys");
            window.RecordKey(Key.G, ModifierKeys.None);
            Shot("9-keys-taken");
            void Shortcuts(string name)
            {
                var list = window.ShortcutsWindow();
                list.ShowActivated = false;
                list.Show();
                list.BeginAnimation(UIElement.OpacityProperty, null);
                Shot(name, (FrameworkElement)list.Content);
                list.Close();
            }
            Shortcuts("9-shortcuts-own");
            window.ResetKeys();
            Shortcuts("9-shortcuts");
            void Card(string name, Window card)
            {
                card.ShowActivated = false;
                card.Show();
                card.BeginAnimation(UIElement.OpacityProperty, null);
                Shot(name, (FrameworkElement)card.Content);
                card.Close();
            }
            Card("9-dialog", new Dialog(window, Loc.T("UnsavedTitle"), Loc.T("UnsavedText"), Loc.T("SaveNow"), Loc.T("DontSave"), Loc.T("Cancel")));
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
