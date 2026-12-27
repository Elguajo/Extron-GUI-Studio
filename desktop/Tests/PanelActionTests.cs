using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;

internal static partial class Program
{
    static void CheckPanelActions(Document home)
    {
        var session = new EditorSession(home);
        foreach (string kind in new[] { "button", "label", "shape", "slider" })
        {
            var key = session.AddLayer(kind, new PixelRect(20, 400, 160, 60));
            Check(session.Selection == key && session.Layer(key)?.Kind == kind && session.Screen("home").Layers[^1].Key == key,
                $"add {kind} selects the new front layer");
        }
        var newLayers = session.Screen("home").Layers;
        Check(string.Join(" ", newLayers.Select(l => $"{l.Data.FindId("objectId")}/{l.Data.FindId("controlId")}")) == "101/ 102/ 103/8101 104/8102 / / / /",
            "a new control has no device numbers, the project's own layers keep theirs");
        Check(session.Document.Behavior is null && Document.Read(session.Document.Serialize()).Serialize() == session.Document.Serialize(), "new basic controls are saved and read back");
        session.Select("mute");
        var rect = session.RectOf("mute");
        session.EditProperty("mute", "W", "200");
        session.EditProperty("mute", "name", "Silence");
        session.EditProperty("mute", "states.normal.text", "Quiet");
        session.EditProperty("mute", "states.normal.fill", "00AA55");
        var layer = session.Layer("mute")!;
        Check(layer.Width == 200 && layer.Name == "Silence" && layer.Data["states"]!["normal"]!["text"]!.GetValue<string>() == "Quiet" &&
            layer.Data["states"]!["normal"]!["fill"]!.GetValue<string>() == "#00AA55", "inspector writes dimensions, name, text and color to the document");
        Check(session.Undo() && session.Layer("mute")!.Data["states"]!["normal"]!["fill"]!.GetValue<string>() == "#284266" && session.Redo(),
            "inspector color is one undo/redo step");
        Reject(() => session.EditProperty("mute", "W", "0"), "inspector rejects zero width");
        Reject(() => session.EditProperty("mute", "controlId", "8102"), "inspector rejects duplicate Control ID");
        Reject(() => session.EditProperty("mute", "states.normal.fill", "bad color"), "inspector rejects invalid color");
        Check(session.RectOf("mute") == rect with { Width = 200 }, "invalid inspector changes keep geometry intact");
        session.DuplicateSelection();
        var copy = session.Selection!;
        session.ReorderSelection(true);
        Check(session.Screen("home").Layers.ToList().FindIndex(l => l.Key == copy) > session.Screen("home").Layers.ToList().FindIndex(l => l.Key == "volume"), "layer order changes through the session");
        session.DeleteSelection();
        Check(session.Layer(copy) is null && session.Undo() && session.Layer(copy) is not null, "delete and undo restore the copied layer");
        session.AddScreen(false);
        string page = session.ActiveScreen;
        session.EditProperty(page, "name", "Audio", screen: true);
        session.EditProperty(page, "background", "#335577", screen: true);
        session.AddScreen(true);
        string popup = session.ActiveScreen;
        Check(session.Screen(page).Name == "Audio" && session.Screen(page).Background == "#335577" && session.Screen(popup).Kind == ScreenKind.Popup, "screen creation promotes Home and edits the new page");
        session.ShowScreen("home");
        session.SetMode(EditorMode.Logic);
        session.CreateLink("mute", page);
        string link = session.Document.Behavior!.Links.Single().Key;
        session.EditLink(link, ControlEvent.Release);
        session.StartTry();
        session.TryPress(rect.X + 5, rect.Y + 5);
        Check(session.TryPage == "home", "edited release action waits for release");
        session.TryRelease();
        Check(session.TryPage == page, "new Logic link navigates in Try");
        session.StopTry();
        session.EditLink(link, null);
        Check(session.Document.Behavior!.Links.Count == 0 && session.Undo() && session.Document.Behavior!.Links.Count == 1, "delete link and undo");

        var window = new EditorWindow();
        foreach (var (name, key) in new[] { ("ButtonTool", Key.B), ("LabelTool", Key.T), ("ShapeTool", Key.R), ("SliderTool", Key.S) })
        {
            var tool = (RadioButton)window.FindName(name);
            Check(tool.IsEnabled && window.ToolKey(key, true) && tool.IsChecked == true, $"{name} is enabled and selected by its shortcut");
        }
        Check(window.PlacementRect("button", new Point(100, 200), new Point(35, 90), false) == new PixelRect(35, 90, 65, 110), "creation drag supports reverse direction in whole panel pixels");
        Check(window.PlacementRect("slider", new Point(1279, 799), new Point(1279, 799), true) == new PixelRect(1040, 760, 240, 40), "click placement near the edge stays inside the panel");
        window.Session.SetMode(EditorMode.Logic);
        Check(window.ActiveTool == "Move" && window.ToolKey(Key.L, true) && ((RadioButton)window.FindName("LinkTool")).IsChecked == true, "Logic switches from creation to the Link tool");
        window.Session.SetMode(EditorMode.Design);
        Check(window.ActiveTool == "Move" && ((Button)window.FindName("NewScreenButton")).IsEnabled, "Design activates the new-screen command");
        window.Session.Select("mute");
        Check(window.InspectorPanel.Sections.SelectMany(s => s.Rows).OfType<FieldPair>().Any(f => f.LeftProperty == "X" && f.RightProperty == "Y") &&
            window.InspectorPanel.Sections.SelectMany(s => s.Rows).OfType<ColorRow>().Any(r => r.First.Property == "states.normal.fill"), "inspector supplies editable geometry and state colors");
        window.Close();
        CheckInspectorCard();
    }

    // The right card in a window: its head, its behaviour lines and a field edited from focus to Enter, Esc or the next selection
    static void CheckInspectorCard()
    {
        var window = new EditorWindow(System.IO.Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json"));
        var session = window.Session;
        T Named<T>(string name) => (T)(window.FindName(name) ?? window.InspectorPanel.FindName(name));
        string Card() => $"{window.InspectorPanel.Line} | {Named<TextBlock>("BehaviorTitle").Text}: {string.Join("; ", window.InspectorPanel.BehaviorLines.Select(b => b.Text))} | " +
            $"{(Named<FrameworkElement>("BehaviorBlock").Visibility == Visibility.Visible ? Named<TextBlock>("BehaviorNote").Text : "hidden")} | {Named<TextBox>("PropsTitle").Tag ?? "fixed"}";
        void Is(string expected, string what)
        {
            if (Card() != expected) throw new Exception($"{what}: {Card()}");
            Console.WriteLine($"PASS right card, {what}: {expected}");
        }
        Is("Home | Page · start page | Links here:  | The start page: shown first in Try. | name", "the start page");
        session.ShowScreen("audio");
        Is("Audio | Page | Links here: Аудио · Press → Audio | A click selects that button. | name", "a page a button opens");
        session.AddScreen(popup: false);
        Is("Page 1 | Page | Links here:  | No links lead here yet. Links are drawn in Logic. | name", "a page nothing opens");
        var built = Edition.Current;
        Edition.Current = built with { SpecialScreen = OfflinePage };
        session.ToggleSpecialScreen();
        session.ShowScreen("offline");
        Is("Offline Page | Offline Page | Links here:  | No links lead here yet. Links are drawn in Logic. | fixed", "the special screen, in a program that makes one");
        Edition.Current = built;
        session.Select("open-volume");
        Is("Громкость | Button · Audio | Behavior: Press → show Volume | A click opens Logic with this button. | name", "a button in Design");
        session.SetMode(EditorMode.Logic);
        Is("Громкость | Button · Audio | Behavior: Press → show Volume |  | fixed", "a button in Logic");
        session.SetMode(EditorMode.Design);
        string label = session.AddLayer("label", new PixelRect(10, 10, 100, 40));
        if (Named<FrameworkElement>("BehaviorBlock").Visibility == Visibility.Visible) throw new Exception("a label has no behaviour");
        string bare = session.AddLayer("button", new PixelRect(10, 60, 100, 40));
        Is("Button 1 | Button · Audio | Behavior:  | No actions. Links are drawn in Logic. | name", "a button without actions");
        session.SelectMany([label, bare]);
        Check(window.InspectorPanel.Line == "2 layers selected | Audio" && Named<TextBox>("PropsTitle").Tag is null && !window.InspectorPanel.CodeShown &&
            Named<FrameworkElement>("BehaviorBlock").Visibility == Visibility.Collapsed, "right card, two layers: the count, no name to edit and no behaviour");

        // The name's own field, as every field of the card: focus opens the edit, Enter writes it, another selection
        // drops it (Esc needs the real keyboard focus)
        var name = Named<TextBox>("PropsTitle");
        void Focus() => name.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, null, name) { RoutedEvent = Keyboard.GotKeyboardFocusEvent });
        void Leave() => name.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, name, null) { RoutedEvent = Keyboard.LostKeyboardFocusEvent });
        using var source = new System.Windows.Interop.HwndSource(0, 0, 0, 0, 0, "keys", IntPtr.Zero);
        void Press(Key key) => name.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        name.ApplyTemplate();
        session.Select(bare);
        var firstClick = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent };
        name.RaiseEvent(firstClick);
        Check(firstClick.Handled, "the first click on an unfocused inspector field is consumed before TextBox can move the caret");
        Focus();
        Check(name.SelectedText == name.Text, "keyboard focus selects the complete inspector field");
        name.Text = "Back";
        Press(Key.Enter);
        bool entered = session.Layer(bare)!.Name == "Back";
        Focus();
        name.Text = "Forward";
        Leave();
        bool left = session.Layer(bare)!.Name == "Forward";
        Focus();
        name.Text = "Lost";
        session.Select(label);
        Leave();
        Check(entered && left && session.Layer(bare)!.Name == "Forward" && session.Layer(label)!.Name == "Label 1",
            "right card, a field: Enter and leaving write it, another selection drops it");
        session.Select(null);
        Focus();
        name.Text = "Mix";
        Press(Key.Enter);
        Check(session.Screen("audio").Name == "Mix" && window.InspectorPanel.Line == "Mix | Page" && session.Undo() && window.InspectorPanel.Line == "Audio | Page",
            "right card, the screen's name is edited the same way and undone");
        window.Close();
    }
}
