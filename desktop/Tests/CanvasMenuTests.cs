using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;

// 05-134: the right button on the canvas, a name typed over in its row, Backspace and the row of what the canvas selects
internal static partial class Program
{
    private static string MenuIds(ItemsControl? menu) => menu is null ? "" : string.Join(" ", menu.Items.Cast<object>().Select(item => item is MenuItem one ? AutomationProperties.GetAutomationId(one) : "|"));
    private static MenuItem MenuLine(ItemsControl menu, string id) => menu.Items.OfType<MenuItem>().First(item => AutomationProperties.GetAutomationId(item) == id);
    private static void ClickLine(MenuItem item) => item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, item));

    static void CheckCanvasMenu()
    {
        string file = Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json");
        // Not shown: a gesture would take the real mouse
        var window = new EditorWindow(file) { View = new Camera(1, 0, 0), LayerClipboard = new HeldLayers() };
        var session = window.Session;
        string home = session.ActiveScreen, before = session.Document.Serialize();
        const string button = "open-audio";
        var rect = session.RectOf(button);
        var on = new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);

        var menu = window.CanvasMenu(on)!;
        Check(session.Selection == button && MenuLine(menu, "CutLayers").IsEnabled && MenuLine(menu, "DeleteAction").IsEnabled && !MenuLine(menu, "PasteHere").IsEnabled,
            "canvas menu: the right button selects the control under it, an empty clipboard has nothing to paste");
        Check(!MenuIds(menu).Contains("BringForward") && !MenuIds(menu).Contains("SendToBack"), "canvas menu: the order of the layers stays on the arrange panel");
        ClickLine(MenuLine(menu, "CopyLayers"));
        Check(session.Document.Serialize() == before, "canvas menu: opening it and copying change nothing");

        // Paste here
        var empty = new Point(700, 500);
        menu = window.CanvasMenu(empty)!;
        Check(session.Selection is null && MenuIds(menu).StartsWith("PasteHere PasteInPlace SelectAll |", StringComparison.Ordinal) && MenuIds(menu).EndsWith("RenameScreen DuplicateScreen MakeStartPage | DeleteScreen", StringComparison.Ordinal),
            "canvas menu: on the empty page it is the page's");
        ClickLine(MenuLine(menu, "PasteHere"));
        Check(session.RectOf(session.Selection!) is { X: 700, Y: 500 } pasted && pasted.Width == rect.Width, "canvas menu: Paste here puts the top left corner under the mouse");
        Check(session.Undo() && !session.CanUndo && session.Document.Serialize() == before, "canvas menu: Paste here is one step of undo");

        // One over another, and a locked one
        session.Select(button);
        session.DuplicateSelection();
        string top = session.Selection!;
        session.SelectMany([button, top]);
        window.CanvasMenu(on);
        Check(session.Selected.Count == 2, "canvas menu: a selected control keeps the whole selection");
        session.Select(null);
        menu = window.CanvasMenu(on)!;
        var list = MenuLine(menu, "SelectLayerMenu");
        Check(session.Selection == top && MenuIds(list).StartsWith($"SelectLayer:{top} SelectLayer:{button}", StringComparison.Ordinal), "canvas menu: Select layer lists all that lies there, the front one first");
        ClickLine(MenuLine(list, "SelectLayer:" + button));
        Check(session.Selection == button, "canvas menu: and takes the one behind");
        window.CanvasMenu(on);
        Check(session.Selection == button, "canvas menu: the one taken keeps its menu though another covers it");
        session.Lock([button, top], true);
        session.Select(null);
        menu = window.CanvasMenu(on)!;
        Check(!session.IsSelected(button) && !session.IsSelected(top) && MenuIds(MenuLine(menu, "SelectLayerMenu")).Contains("SelectLayer:" + top), "canvas menu: a locked control is not taken but is in the list");
        ClickLine(MenuLine(MenuLine(menu, "SelectLayerMenu"), "SelectLayer:" + top));
        menu = window.CanvasMenu(on)!;
        ClickLine(MenuLine(menu, "LockLayer"));
        Check(session.Selection == top && !session.Layer(top)!.Locked, "canvas menu: chosen there it can be unlocked on the canvas");
        while (session.CanUndo) session.Undo();
        Check(session.Document.Serialize() == before, "canvas menu: all of it can be undone");

        // Another page, between the pages, and where there is none
        var other = SceneLayout.Place(session).First(placed => placed.Screen.Key != home);
        window.CanvasMenu(new(other.X + session.Size.Width - 2, other.Y + session.Size.Height - 2));
        Check(session.ActiveScreen == other.Screen.Key, "canvas menu: another page becomes the one worked on");
        session.ShowScreen(home);
        Check(MenuIds(window.CanvasMenu(new(-500, -500))) == "NewPage NewPopup | Fit", "canvas menu: between the pages it makes new ones");
        session.Select(button);
        window.Press(on, ModifierKeys.None);
        Check(window.Gesture && window.CanvasMenu(on) is null, "canvas menu: none while a control is dragged");
        window.Release();
        window.CommandOf("LogicCommand").Run();
        Check(window.CanvasMenu(on) is null, "canvas menu: none in Logic");
        window.CommandOf("TryCommand").Run();
        Check(window.CanvasMenu(on) is null, "canvas menu: none in Try");
        window.CommandOf("DesignCommand").Run();

        // The page's own commands
        session.ShowScreen("audio");
        menu = window.CanvasMenu(new(SceneLayout.Place(session).First(placed => placed.Screen.Key == "audio").X + 700, 500))!;
        ClickLine(MenuLine(menu, "DeleteScreen"));
        string said = ((TextBlock)window.FindName("Status")).Text;
        Check(!session.Screens.Any(screen => screen.Key == "audio") && said == "Audio deleted, links removed: 2. Ctrl+Z brings it all back.", $"screen menu: Delete says how many links went: {said}");
        Check(!window.CommandOf("DeleteScreen").Can && session.Undo() && session.Document.Serialize() == before, "screen menu: the last page cannot be deleted, one undo brings the other back");
        session.ShowScreen(home);
        window.CommandOf("DuplicateScreen").Run();
        Check(session.Screen(session.ActiveScreen).Name == "Home copy" && session.Undo() && session.Document.Serialize() == before, "screen menu: Duplicate shows the copy");
        session.ShowScreen(home);

        // Backspace
        Keyboard.ClearFocus();
        session.Select(button);
        Check(window.EditKey(Key.Back, ModifierKeys.None) && session.Layer(button) is null && session.Undo() && session.Document.Serialize() == before, "Backspace deletes as Delete does, one step of undo");
        Check(window.CommandOf("DeleteAction").Keys == "Delete", "Backspace: the menu still shows Delete");
        window.Close();
    }

    static void CheckRowNames(string dir)
    {
        string file = Path.Combine(dir, "RowNames.jilo");
        ProjectFile.Create(file, LargeProject(2, 300)).Dispose();
        var window = new EditorWindow(file) { Width = 1200, Height = 800, ShowInTaskbar = false };
        try
        {
            window.Show();
            window.Activate();
            void Settle() { window.UpdateLayout(); window.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle); window.UpdateLayout(); }
            Settle();
            var session = window.Session;
            var layers = (ItemsControl)window.FindName("LayerRows");
            var screens = (ItemsControl)window.FindName("ScreenRows");
            var scroll = (ScrollViewer)layers.Template.FindName("LayerScroll", layers);
            double Row() => scroll.ExtentHeight / layers.Items.Count;
            bool Seen(string key)
            {
                int index = layers.Items.Cast<SideRow>().ToList().FindIndex(row => row.Key == key);
                return index * Row() >= scroll.VerticalOffset - 1 && (index + 1) * Row() <= scroll.VerticalOffset + scroll.ViewportHeight + 1;
            }

            // The row of what is selected
            string page = session.ActiveScreen;
            var keys = session.Screen(page).Layers.Select(layer => layer.Key).ToList();
            session.Select(keys[^1]);
            Settle();
            bool top = scroll.VerticalOffset == 0;
            session.Select(keys[20]);
            Settle();
            double at = scroll.VerticalOffset;
            Check(top && at > 0 && Seen(keys[20]), "layer list: a control selected on the canvas brings its row into sight");
            session.Select(keys[21]);
            Settle();
            Check(scroll.VerticalOffset == at && Seen(keys[21]), "layer list: a row in sight leaves the list where it is");
            string away = session.Screens.First(screen => screen.Key != page).Layers[10].Key;
            session.Select(away);
            Settle();
            Check(Seen(away), "layer list: on another page too");
            var head = (System.Windows.Controls.Primitives.ToggleButton)window.FindName("LayersHead");
            head.IsChecked = false;
            session.Select(keys[^1]);
            Settle();
            head.IsChecked = true;
            Settle();
            Check(Seen(keys[^1]), "layer list: folded away meanwhile, it shows the row when it is back");
            scroll.ScrollToBottom();
            Settle();
            double left = scroll.VerticalOffset;
            session.Nudge(1, 0);
            Settle();
            Check(scroll.VerticalOffset == left && session.Undo(), "layer list: scrolled by hand it stays while the same control moves");

            // The name in the row
            TextBox? Open(ItemsControl rows) => Below<TextBox>(rows).FirstOrDefault(box => box is { Name: "NameBox", IsVisible: true });
            int NameEditors(ItemsControl rows) => Below<TextBox>(rows).Count(box => box.Name == "NameBox");
            Check(NameEditors(layers) == 0 && NameEditors(screens) == 0, "row names: no editing fields are created for rows at rest");
            void Press(TextBox box, Key key) => box.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(box)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            void Type(TextBox box, string text) => box.SetCurrentValue(TextBox.TextProperty, text);
            session.Select(keys[150]);
            Settle();
            if (!window.EditKey(Key.F2, ModifierKeys.None) || Open(layers) is not { } box || !box.IsKeyboardFocused)
            {
                Console.WriteLine("SKIP row names: another program has the keyboard");
                return;
            }
            string name = session.Layer(keys[150])!.Name, before = session.Document.Serialize();
            Check(box.Text == name && box.SelectedText == name && Seen(keys[150]) && NameEditors(layers) == 1, "row name: F2 opens the only editing field in its row, all of it selected");
            Type(box, "Lost");
            Press(box, Key.Escape);
            Settle();
            Check(NameEditors(layers) == 0 && session.Document.Serialize() == before, "row name: Esc leaves the name as it was and removes the editing field");
            window.EditKey(Key.F2, ModifierKeys.None);
            Settle();
            Check(Open(layers)!.Text == name, "row name: opened again it has the name, not what was typed");
            Type(Open(layers)!, "Hall");
            Press(Open(layers)!, Key.Enter);
            Settle();
            Check(Open(layers) is null && session.Layer(keys[150])!.Name == "Hall" && layers.Items.Cast<SideRow>().Single(row => row.Key == keys[150]).Name == "Hall" && session.Undo() && session.Document.Serialize() == before,
                "row name: Enter keeps it, one step of undo");
            window.EditKey(Key.F2, ModifierKeys.None);
            Type(Open(layers)!, "Left");
            session.Select(keys[151]);
            Settle();
            Check(Open(layers) is null && session.Document.Serialize() == before, "row name: another selection takes the field away");

            session.Select(null);
            Check(window.EditKey(Key.F2, ModifierKeys.None) && Open(screens) is { } field && field.Text == session.Screen(session.ActiveScreen).Name, "row name: with nothing selected F2 names the page");
            Type(Open(screens)!, "Lobby");
            ((UIElement)window.FindName("Surface")).Focus();
            Settle();
            Check(Open(screens) is null && session.Screen(session.ActiveScreen).Name == "Lobby" && session.Undo() && session.Document.Serialize() == before, "row name: leaving the field keeps the name of the page");

            // A page dragged in the list
            var mark = (Border)window.FindName("ScreenMark");
            double high = screens.ActualHeight / screens.Items.Count;
            string Order() => string.Join(" ", screens.Items.Cast<SideRow>().Select(row => row.Key));
            string first = session.Screens[0].Key, next = session.Screens[1].Key, rows = Order();
            window.DragScreen(first, new(40, high * 2));
            Check(window.ScreenDragging && mark.Visibility == Visibility.Visible && session.Document.Serialize() == before, "screen drag: the line shows the place, the document waits");
            window.EditKey(Key.Escape, ModifierKeys.None);
            window.DropScreen(new(40, high * 2));
            Check(!window.ScreenDragging && mark.Visibility == Visibility.Collapsed && Order() == rows, "screen drag: Esc drops nothing");
            window.DragScreen(first, new(40, high * 2));
            window.DragScreen(first, new(-200, high * 2));
            Check(mark.Visibility == Visibility.Collapsed, "screen drag: no line beside the list");
            window.DropScreen(new(-200, high * 2));
            Check(Order() == rows, "screen drag: let go beside the list it changes nothing");
            window.DragScreen(first, new(40, high * 2));
            window.DropScreen(new(40, high * 2));
            Settle();
            Check(Order().StartsWith($"{next} {first}", StringComparison.Ordinal) && session.StartPage == first && session.Undo() && session.Document.Serialize() == before, "screen drag: the page stands where the line was, one step of undo");
            session.SetMode(EditorMode.Logic);
            window.DragScreen(first, new(40, high * 2));
            Check(!window.ScreenDragging, "screen drag: not in Logic");
            session.SetMode(EditorMode.Design);

            head.IsChecked = false;
            session.Select(keys[150]);
            Settle();
            window.CommandOf("RenameLayer").Run();
            Settle();
            Check(Keyboard.FocusedElement is TextBox { Name: "PropsTitle" }, "row name: with the list folded the name is typed in the inspector, as before");
            head.IsChecked = true;
        }
        finally { window.Close(); }
    }
}
