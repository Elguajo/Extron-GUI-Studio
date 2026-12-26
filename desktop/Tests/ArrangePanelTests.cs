using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Extron.Studio.Core;
using Extron.Studio.Core.Panels;
using Extron.Studio.Windows;

// 05-014: the arrange panel in a shown window. Its groups run, list and turn over their commands as Illustrator's
// toolbar groups; the panel docks at either side, comes off and remembers its place (05-041).
internal static partial class Program
{
    static void CheckArrangePanel()
    {
        var saved = AppSettings.Current;
        saved.Panels.Clear();
        saved.Toolbar = [.. AligningTools];  // the set up to 0.3.6: its groups are still in the list
        saved.Language = "en";
        var window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        ChangeDpi(window, 96);  // the sizes below are for 100 %; the other scales are CheckSeams' (05-053)
        window.UpdateLayout();
        var w = window.Session;
        string untouched = w.Document.Serialize();
        T Part<T>(string name) => (T)(window.FindName(name) ?? window.InspectorPanel.FindName(name));
        var bar = Part<Card>("ArrangeBar");
        var left = Part<Card>("LeftPanel");
        var space = Part<FrameworkElement>("Workspace");
        Button alignX = window.ToolOf("GroupAlignX")!, gaps = window.ToolOf("GroupSpace")!, order = window.ToolOf("GroupOrder")!;
        void Click(ButtonBase button) { button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); window.UpdateLayout(); }
        static MenuItem Item(Button button, string header) => button.ContextMenu.Items.Cast<MenuItem>().First(item => (string)item.Header == header);
        static void Choose(MenuItem item) => item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        string Order() => string.Join(",", w.Screen("home").Layers.Select(layer => layer.Key));
        Point At() { window.UpdateLayout(); return bar.TranslatePoint(new Point(), space); }

        // What can be run
        w.Select(null);
        Check(bar.IsVisible && !alignX.IsEnabled && !gaps.IsEnabled && !order.IsEnabled && (string)alignX.ToolTip == "Align left · select a layer",
            "arrange panel: nothing selected, the groups are off and say what they need");
        w.SelectMany(["mute", "volume"]);
        Check(alignX.IsEnabled && !gaps.IsEnabled && order.IsEnabled && (string)gaps.ToolTip == "Equal horizontal gaps · select three layers" &&
            (string)alignX.ToolTip == "Align left (Alt+A)", "arrange panel: two layers align and stack, gaps ask for a third");

        // Click runs the shown command, Alt+click only turns to the next, the list runs and leaves its choice on the button
        w.SelectMany(["title", "mute", "volume"]);
        Click(alignX);
        Check(w.RectOf("volume").X == 112 && w.RectOf("mute").X == 112 && w.Undo() && !w.CanUndo, "arrange panel: a click aligns, one undo step");
        window.PressArrange("GroupAlignX", ModifierKeys.Alt);
        Check(!w.CanUndo && (string)alignX.ToolTip == "Align horizontal centers (Alt+H)", "arrange panel: Alt+click shows the next command and moves nothing");
        window.PressArrange("GroupAlignX", ModifierKeys.Alt);
        window.PressArrange("GroupAlignX", ModifierKeys.Alt);
        Check((string)alignX.ToolTip == "Align left (Alt+A)", "arrange panel: Alt+click comes round to the first command");
        window.OpenArrange("GroupSpace");
        Check(gaps.ContextMenu.IsOpen && gaps.ContextMenu.Items.Count == 3 && Item(gaps, "Equal vertical gaps").InputGestureText == "Ctrl+Alt+V", "arrange panel: a group lists its commands with their keys");
        Choose(Item(gaps, "Equal vertical gaps"));
        gaps.ContextMenu.IsOpen = false;
        Check(w.RectOf("mute").Y == 171 && w.RectOf("volume").Y == 244 && (string)gaps.ToolTip == "Equal vertical gaps (Ctrl+Alt+V)" && w.Undo() && !w.CanUndo,
            "arrange panel: a command from the list runs and stays on the button");

        // Order: Illustrator's keys and the list
        w.Select("title");
        window.OpenArrange("GroupOrder");
        Choose(Item(order, "Bring to front"));
        Check(Order() == "card,mute,volume,title" && w.CanUndo && !w.CanReorder(true), "arrange panel: to the front");
        window.OpenArrange("GroupOrder");
        Check(!Item(order, "Bring to front").IsEnabled && !Item(order, "Bring forward").IsEnabled && Item(order, "Send to back").IsEnabled, "arrange panel: at the front only the way back is open");
        order.ContextMenu.IsOpen = false;
        Check(window.EditKey(Key.OemOpenBrackets, ModifierKeys.Control) && Order() == "card,mute,title,volume" &&
            window.EditKey(Key.OemOpenBrackets, ModifierKeys.Control | ModifierKeys.Shift) && Order() == "title,card,mute,volume" &&
            window.EditKey(Key.OemCloseBrackets, ModifierKeys.Control) && Order() == "card,title,mute,volume" &&
            window.EditKey(Key.OemCloseBrackets, ModifierKeys.Control | ModifierKeys.Shift) && Order() == "card,mute,volume,title",
            "Ctrl+[ and ] step a layer, with Shift it goes to the end");
        while (w.Undo()) { }
        Check(w.Document.Serialize() == untouched, "arrange panel: undo returns the document");

        // Docked (05-041): a flat column of the window's frame beside the left panel, along with its folding
        var right = Part<Card>("RightPanel");
        var zone = ((Grid)space).Children.OfType<Border>().First(part => System.Windows.Automation.AutomationProperties.GetAutomationId(part) == "DockZone");
        double tallest = space.ActualHeight;
        double Beside() { window.UpdateLayout(); return left.TranslatePoint(new Point(left.ActualWidth, 0), space).X; }
        double Inner() { window.UpdateLayout(); return right.TranslatePoint(new Point(), space).X; }
        bool DockedLeft() => At() == new Point(Beside(), 0) && bar.ActualHeight == tallest && bar.Flat && bar.CornerRadius == default && bar.BorderThickness == new Thickness(0, 0, 1, 0);
        bool Loose() => !bar.Flat && bar.CornerRadius.TopLeft == 12 && bar.BorderThickness == new Thickness(1) && bar.ActualHeight < 320;
        Check(DockedLeft() && bar.ActualWidth == 43, "arrange panel: docked it is a flat column beside the left panel, the whole height, no shadow");
        var grip = Part<Thumb>("ArrangeGripThumb");
        var fold = (Button)((DockPanel)((DockPanel)left.Child).Children[0]).Children[0];
        Click(fold);
        Check(left.ActualWidth < 100 && DockedLeft(), "arrange panel: follows the left panel when it folds");
        Click(fold);
        Check(left.ActualWidth == 256 && DockedLeft(), "arrange panel: and when it opens");
        window.CommandOf("Fit").Run();
        double fitted = window.View.X, scale = window.View.Scale;

        // Dragged off by the head: a card with a shadow under the mouse, the field takes its room
        Point Head() => At() + new Vector(20, 12);
        void Drag(Point to) { window.StartArrange(Head()); window.DragArrange(to); window.UpdateLayout(); }
        var head = Head();
        window.StartArrange(head);
        window.DragArrange(new(head.X + 1, head.Y));
        Check(DockedLeft(), "arrange panel: a hand that shakes does not take it off");
        window.DragArrange(new(620, 312));
        Check(Loose() && Math.Abs(At().X - 600) <= 1 && Math.Abs(At().Y - 300) <= 1 && !zone.IsVisible && window.View.X == fitted, "arrange panel: dragged off by the head it is a card under the mouse, the field does not jump meanwhile");
        window.EndArrange();
        var free = At();
        Check(Loose() && Math.Abs(free.X - 600) <= 1 && (window.View.X < fitted || window.View.Scale > scale), "arrange panel: let go it stays there, the field takes the room left");
        Click(fold);
        Check(At() == free, "arrange panel: free, it does not follow the left panel");
        Click(fold);
        Check(AppSettings.Load(AppSettings.DefaultPath).Panels["ArrangeBar"] is { X: > 0 and < 1, Y: > 0 and < 1 }, "arrange panel: its place is saved");
        window.MoveArrange(99999, 99999);
        var corner = At();
        Check(corner.X + bar.ActualWidth <= space.ActualWidth && corner.Y + bar.ActualHeight <= space.ActualHeight, "arrange panel: cannot leave the window");
        window.MoveArrange(-500, -500);
        Check(At() is { X: >= 0, Y: >= 0 }, "arrange panel: nor past the top left corner");

        // Back: the zone shows the place, at both edges
        window.MoveArrange(600, 300);
        Drag(new(Beside() + 25, 300));
        Check(!zone.IsVisible && Loose(), "arrange panel: farther than 24 px from the left panel it stays free");
        window.DragArrange(new(Beside() + 20, 300));
        window.UpdateLayout();
        Check(zone.IsVisible && zone.TranslatePoint(new Point(), space) == new Point(Beside(), 0) && zone.RenderSize == new Size(43, tallest), "arrange panel: near the left panel the zone shows the column's place");
        window.EndArrange(cancel: true);
        Check(Loose() && Math.Abs(At().X - 600) <= 1 && !zone.IsVisible, "arrange panel: the mouse taken away puts it back");
        Drag(new(Beside() + 20, 300));
        window.EndArrange();
        Check(DockedLeft() && !zone.IsVisible && Math.Abs(window.View.X - fitted) < 0.01, "arrange panel: let go there it is docked, everything as it was");
        Drag(new(Inner() - 10, 300));
        Check(zone.IsVisible && zone.TranslatePoint(new Point(43, 0), space).X == Inner(), "arrange panel: the zone at the right, beside the inspector");
        window.EndArrange();
        Check(At() == new Point(Inner() - 43, 0) && bar.Flat && bar.BorderThickness == new Thickness(1, 0, 0, 0) && bar.ActualHeight == tallest &&
            AppSettings.Load(AppSettings.DefaultPath).Panels["ArrangeBar"] is { X: null, Side: DockSide.Right }, "arrange panel: docked at the right, saved");
        window.OpenArrange("GroupAlignX");
        Check(alignX.ContextMenu.Placement == PlacementMode.Left, "arrange panel: at the right its lists open to the left, over the canvas");
        alignX.ContextMenu.IsOpen = false;

        // Without a mouse: the head's menu, the … menu and the command
        string Places() => string.Join(" | ", window.ArrangeHeadMenu().Items.Cast<MenuItem>().Select(item => $"{item.Header}{(item.IsEnabled ? "" : " -")}"));
        Check(Places() == "Detach | Dock left | Dock right - | Two columns | Customize toolbar…", "arrange panel: the head's menu");
        window.ArrangeHeadMenu().Items.Cast<MenuItem>().First(item => (string)item.Header == "Dock left").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Check(DockedLeft(), "arrange panel: the head's menu docks it at the left");
        window.CommandOf("DetachArrange").Run();
        Check(Loose() && window.CommandOf("DetachArrange").On!() && Math.Abs(At().X - Beside() - 24) <= 1 && Math.Abs(At().Y - 24) <= 1 && Places() == "Detach - | Dock left | Dock right | Two columns | Customize toolbar…", "arrange panel: the command detaches it beside its place");
        window.CommandOf("DetachArrange").Run();
        Check(DockedLeft() && !window.CommandOf("DetachArrange").On!(), "arrange panel: and docks it again");

        // Another size does not take the strip from under the mouse, or a double click on it would miss
        void Wider() { grip.RaiseEvent(new DragStartedEventArgs(0, 0)); grip.RaiseEvent(new DragCompletedEventArgs(0, 0, false)); }
        Wider();
        Check(At() == new Point(Beside(), 0) && bar.ActualWidth == 77 && bar.ActualHeight == tallest, "arrange panel: docked, two columns widen it where it stands");
        Wider();
        window.MoveArrange(600, 300);
        var held = At();
        Wider();
        var wider = At();
        Wider();
        Check(wider == held && At() == held, "arrange panel: free, two columns and back leave its corner");
        window.ResetBars();
        window.UpdateLayout();
        Check(DockedLeft(), "arrange panel: the reset docks it");

        // Columns and contents
        double tall = bar.ActualHeight, narrow = bar.ActualWidth;
        void Strip() => grip.RaiseEvent(new DragCompletedEventArgs(0, 0, false));
        grip.RaiseEvent(new DragStartedEventArgs(0, 0));
        Strip();
        window.UpdateLayout();
        Check(bar.ActualWidth > narrow && bar.ActualHeight == tall && AppSettings.Load(AppSettings.DefaultPath).Panels["ArrangeBar"].Wide, "arrange panel: a click on its strip gives two columns");
        window.ResetBars();
        window.UpdateLayout();
        Check(bar.ActualWidth == narrow && AppSettings.Load(AppSettings.DefaultPath).Panels.Count == 0, "arrange panel: the reset returns its place and column");

        // Only Design arranges; the bottom bar keeps its tools
        w.SetMode(EditorMode.Logic);
        Check(!bar.IsVisible && window.ToolBarShown, "Logic: the arrange panel is hidden, the bottom bar stays");
        w.SetMode(EditorMode.Design);
        Check(bar.IsVisible, "back in Design it is there");
        w.StartTry();
        Check(!bar.IsVisible, "Try: hidden");
        w.StopTry();
        Check(bar.IsVisible && w.Document.Serialize() == untouched, "after Try it is back, the document never changed");
        saved.Language = "en";
        window.Close();
        saved.Toolbar = null;
    }

    private static readonly string[] AligningTools = ["GroupAlignX", "GroupAlignY", "GroupSpace", "GroupOrder"];

    // 05-058: what stands there now that aligning is on the Control Panel
    static void CheckUsualTools()
    {
        var (window, _) = FillingWindow();
        var w = window.Session;
        string untouched = w.Document.Serialize();
        void Click(string item) { window.ToolOf(item)!.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); window.UpdateLayout(); }
        string Tip(string item) => (string)window.ToolOf(item)!.ToolTip;
        bool On(string item) => window.ToolOf(item)!.IsEnabled;
        const string take = "command:CopyLook", give = "command:PasteLook";
        Check(Toolbar.Usual.All(item => window.ToolOf(item) is not null) && window.ToolOf("GroupAlignX") is null && window.ToolOf("GroupSpace") is null, "toolbar: size, order in place, look and layer order; aligning is on the Control Panel");
        w.Select(null);
        Check(Toolbar.Usual.All(item => !On(item)) && Tip("GroupSize") == "Same size · select two layers" && Tip("GroupTidy") == "Tidy into a row · select two layers" &&
            Tip(take) == "Copy appearance · select one layer" && Tip(give) == "Paste appearance · copy an appearance first" && Tip("GroupOrder") == "Bring to front · select a layer", "toolbar: every dimmed tool says what it waits for");

        w.SelectMany(["mute", "volume"]);
        Click("GroupSize");
        Check(w.RectOf("volume") == new PixelRect(330, 230, 172, 66) && w.Undo() && !w.CanUndo, "toolbar: the same size by a click, one undo step");
        Click("GroupTidy");
        Check(w.RectOf("volume") == new PixelRect(330, 218, 440, 40) && w.Undo() && !w.CanUndo, "toolbar: a row by a click");
        window.PressArrange("GroupTidy", ModifierKeys.Alt);
        Click("GroupTidy");
        Check(w.RectOf("volume") == new PixelRect(112, 330, 440, 40) && w.Undo(), "toolbar: a column after Alt+click");

        // The look: from a button to a label, then into another project
        w.Select("mute");
        w.EditSelection("font.size", "31");
        Click(take);
        Check(!On(give) || w.CanUndo, "toolbar: taking a look changes nothing");
        w.Select("card");
        Check(!On(give) && Tip(give) == "Paste appearance · select a layer of the same kind", "toolbar: a shape cannot take a button's look");
        w.Select("title");
        Check(On(give) && Tip(give) == "Paste appearance (Ctrl+Shift+B)", "toolbar: a label can take its font");
        Click(give);
        Check(w.Layer("title")!.Data["font"]!["size"]!.GetValue<int>() == 31 && w.Undo(), "toolbar: the look is given by a click");
        window.EditKey(Key.B, ModifierKeys.Control | ModifierKeys.Shift);
        Check(w.Layer("title")!.Data["font"]!["size"]!.GetValue<int>() == 31, "Ctrl+Shift+B gives it too");
        while (w.Undo()) { }
        window.EditKey(Key.C, ModifierKeys.Control | ModifierKeys.Shift);
        Check(!w.CanUndo && w.Document.Serialize() == untouched, "Ctrl+Shift+C takes a look and the project stays as it was");
        window.Close();
    }

    // 05-046: the user fills the vertical toolbar, as Illustrator's
    static void CheckToolbar()
    {
        var (window, saved) = FillingWindow(tools: AligningTools);
        var w = window.Session;
        string untouched = w.Document.Serialize();
        T Part<T>(string name) => (T)(window.FindName(name) ?? window.InspectorPanel.FindName(name));
        var space = Part<FrameworkElement>("Workspace");
        Card bar = Part<Card>("ArrangeBar"), card = Part<Card>("CustomizeCard");
        StackPanel list = Part<StackPanel>("CustomizeList");
        var tools = Part<WrapPanel>("ArrangeTools");
        var more = Part<Button>("ArrangeMore");
        void Click(ButtonBase button) { button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); window.UpdateLayout(); }
        Rect At(FrameworkElement of) { window.UpdateLayout(); return new(of.TranslatePoint(new Point(), space), of.RenderSize); }
        string Short(object item) => ((string)item).Replace("command:", "", StringComparison.Ordinal).Replace("Group", "", StringComparison.Ordinal);
        string On() => string.Join(" ", tools.Children.Cast<FrameworkElement>().Select(part => part is Button tool ? Short(tool.DataContext) : "|"));
        Button Line(string item) => list.Children.OfType<Button>().First(line => Equals(line.DataContext, item));
        Point Middle(string item, double down) { var at = At(window.ToolOf(item)!); return new(at.X + at.Width / 2, at.Y + at.Height / 2 + down); }
        const string down = "command:SpaceVertical", back = "command:SendToBack", usual = "AlignX AlignY | Space | Order";

        // … opens the list of all tools beside it
        w.Select("mute");
        Check(On() == usual, "toolbar: what it holds at first, a line between menus");
        Click(more);
        Check(window.Customizing && At(card).X == At(bar).Right + 12 && Part<TextBlock>("CustomizeTitle").Text == "Toolbar" && ((StackPanel)window.ControlPanel.FindName("ControlItems")).IsVisible &&
            window.CommandOf("CustomizeTools").On!() && !window.CommandOf("CustomizeBar").On!(), "toolbar: … opens the list beside it, the Control Panel stays as it is");
        Check(Equals(Line("GroupSpace").Tag, "on") && Line(back).Tag is null && window.ToolOf("GroupSpace")!.IsEnabled, "toolbar: the list marks the tools that stand there");
        string listed = string.Join(" ", list.Children.OfType<Button>().Select(line => Short(line.DataContext)));
        Check(listed == "Size Tidy Look Order AlignX AlignY Space CopyLook PasteLook AlignLeft AlignHorizontalCenter AlignRight AlignTop AlignVerticalCenter AlignBottom SpaceHorizontal SpaceVertical SameWidth SameHeight SameSize TidyRow TidyColumn TidyGrid BringToFront BringForward SendBackward SendToBack",
            $"toolbar: the list has the tools alone, no files, edits, windows or help ({listed})");
        Click(Line(back));
        Click(Line(down));
        Check(On() == usual + " SendToBack | SpaceVertical" && Equals(Line(down).Tag, "on") && AppSettings.Load(AppSettings.DefaultPath).Toolbar!.Count == 6, "toolbar: a click in the list adds a tool, saved at once");
        Click(window.ToolOf("GroupSpace")!);
        Check(On() == "AlignX AlignY | Order SendToBack | SpaceVertical" && Line("GroupSpace").Tag is null && !w.CanUndo && window.ToolOf("GroupSpace") is null, "toolbar: a click on a tool takes it off and runs nothing");

        // Where a dragged tool lands
        Check(window.DropAt(Middle("GroupAlignY", -6)) == 1 && window.DropAt(Middle("GroupAlignY", 6)) == 2 && window.DropAt(new(At(bar).X + 20, space.ActualHeight - 20)) == 5 &&
            window.DropAt(new(space.ActualWidth / 2, 300)) is null, "toolbar: a tool lands before the one whose upper half it is over, past the last at the end, over the canvas nowhere");
        window.PlaceTool("GroupOrder", 0);
        Check(On() == "Order | AlignX AlignY | SendToBack | SpaceVertical", "toolbar: a tool moves along it");

        // The keyboard does the same
        window.ToolOf("GroupOrder")!.Focus();
        bool moved = window.CustomizeKey(Key.Down, ModifierKeys.Control) && On().StartsWith("AlignX | Order | AlignY", StringComparison.Ordinal);
        Check(moved && (FocusManager.GetFocusedElement(window) as Button)?.DataContext is "GroupOrder", "toolbar: Ctrl+Down moves a tool, the keyboard stays on it");
        int layers = w.Screen("home").Layers.Count;
        Check(window.CustomizeKey(Key.Delete, ModifierKeys.None) && On() == "AlignX AlignY | SendToBack | SpaceVertical" && w.Selection == "mute" && w.Screen("home").Layers.Count == layers, "toolbar: Delete takes the tool off, not the layer");
        void Turn() { window.StartArrange(At(bar).TopLeft + new Vector(20, 12)); window.EndArrange(); }
        Turn();
        var pair = At(window.ToolOf("GroupAlignY")!);
        Check(On() == "AlignX AlignY SendToBack SpaceVertical" && pair.Y == At(window.ToolOf("GroupAlignX")!).Y && window.DropAt(new(pair.X + 6, pair.Y + 16)) == 1 && window.DropAt(new(pair.X + 26, pair.Y + 16)) == 2 &&
            At(card).X == At(bar).Right + 12, "toolbar: in two columns the halves are left and right, no lines, the list makes room");
        Turn();
        Check(window.CustomizeKey(Key.Escape, ModifierKeys.None) && !window.Customizing && w.Selection == "mute" && On() == "AlignX AlignY | SendToBack | SpaceVertical", "toolbar: Esc closes the list and keeps the selection");

        // A command that stands alone: its keys in the tip, no corner, a click runs it
        var one = window.ToolOf(back)!;
        window.UpdateLayout();
        FrameworkElement Corner(Button tool) => (FrameworkElement)tool.Template.FindName("Corner", tool);
        Check((string)one.ToolTip == "Send to back (Ctrl+Shift+[)" && !Corner(one).IsVisible && Corner(window.ToolOf("GroupAlignX")!).IsVisible, "toolbar: a command has its keys in the tip and no corner, a group has one");
        Click(one);
        Check(w.Screen("home").Layers[0].Key == "mute" && w.Undo() && !w.CanUndo, "toolbar: a click runs the command, one undo step");
        w.Select(null);
        Check(!one.IsEnabled, "toolbar: a command that cannot run is dimmed");

        // Everything off, more than fits, the reset
        double high = window.Height;
        window.CommandOf("CustomizeTools").Run();
        foreach (var tool in tools.Children.OfType<Button>().ToList()) Click(tool);
        Check(On() == "" && bar.IsVisible && more.IsVisible && window.DropAt(new(At(bar).X + 20, 200)) == 0, "toolbar: empty it keeps its … and takes a tool");
        foreach (string item in list.Children.OfType<Button>().Select(line => (string)line.DataContext).ToList()) window.PlaceTool(item, 0);
        window.Height = 480;
        Check(At(tools).Height > space.ActualHeight && At(more).Bottom <= space.ActualHeight, "toolbar: with more tools than fit … is still in the window");
        window.Height = high;
        Click(Part<Button>("CustomizeReset"));
        Check(On() == "Size | Tidy | CopyLook PasteLook | Order" && AppSettings.Load(AppSettings.DefaultPath).Toolbar is null && !Part<Button>("CustomizeReset").IsEnabled, "toolbar: the reset returns the usual tools");
        window.PlaceTool(down, 0);
        window.ResetBars();
        Check(On().StartsWith("SpaceVertical", StringComparison.Ordinal), "toolbar: Reset panels returns the places, not the tools");

        // Free, at the right, hidden, another mode
        window.DetachArrange(true);
        window.MoveArrange(space.ActualWidth - 420, 100);
        Check(At(card).Right == At(bar).X - 12, "toolbar: beside a free one the list stands where there is room");
        window.DetachArrange(false, DockSide.Right);
        Check(At(card).Right == At(bar).X - 12, "toolbar: docked at the right the list is on its left");
        window.CommandOf("ArrangeBar").Run();
        Check(!bar.IsVisible && !window.Customizing, "toolbar: hidden, its list goes too");
        window.CommandOf("CustomizeTools").Run();
        Check(bar.IsVisible && window.Customizing, "toolbar: asked to be filled it is back");
        w.SetMode(EditorMode.Logic);
        Check(!window.Customizing && !bar.IsVisible && !window.CommandOf("CustomizeTools").Can, "toolbar: only Design has it, the list closes");
        w.SetMode(EditorMode.Design);
        Check(w.Document.Serialize() == untouched, "toolbar: the project is not touched");
        window.Close();

        // Another start; what 0.3.4 kept as groups taken off
        (window, _) = FillingWindow(keep: true);
        Check(window.ToolOf(down) is not null, "toolbar: the next start has the same tools");
        window.Close();
        saved.Toolbar = ["GroupOrder", "command:SaveProject", down, "command:AddButton"];
        (window, _) = FillingWindow(keep: true);
        Check(window.ToolOf("GroupOrder") is not null && window.ToolOf(down) is not null && window.ToolOf("command:SaveProject") is null && window.ToolOf("command:AddButton") is null, "toolbar: menu commands put there in 0.3.5 are gone, the tools stay");
        window.Close();
        string old = Path.Combine(Path.GetTempPath(), $"studio-old-{Guid.NewGuid():N}.json");
        File.WriteAllText(old, """{ "HiddenTools": ["GroupSpace"] }""");
        var read = AppSettings.Load(old);
        File.Delete(old);
        Check(read is { HiddenTools.Count: 0, Toolbar: ["GroupAlignX", "GroupAlignY", "GroupOrder"] }, "toolbar: a group taken off in 0.3.4 stays off");
        saved.Toolbar = null;
        saved.Panels.Clear();
        saved.Save();
    }

    // 05-046: the user chooses the sections of the properties panel, as the panels of Figma and GUI Designer have them
    static void CheckPanelSections()
    {
        var (window, saved) = FillingWindow();
        var w = window.Session;
        string untouched = w.Document.Serialize();
        T Part<T>(string name) => (T)(window.FindName(name) ?? window.InspectorPanel.FindName(name));
        var space = Part<FrameworkElement>("Workspace");
        Card right = Part<Card>("RightPanel"), card = Part<Card>("CustomizeCard");
        StackPanel list = Part<StackPanel>("CustomizeList"), chips = Part<StackPanel>("SectionChips");
        FrameworkElement body = Part<FrameworkElement>("PropertiesBody"), behavior = Part<FrameworkElement>("BehaviorBlock"), more = Part<FrameworkElement>("SectionsMore");
        void Click(ButtonBase button) { button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); window.UpdateLayout(); }
        Rect At(FrameworkElement of) { window.UpdateLayout(); return new(of.TranslatePoint(new Point(), space), of.RenderSize); }
        string Titles() => string.Join(" ", window.InspectorPanel.Sections.Select(section => section.Title)) + (behavior.Visibility == Visibility.Visible ? " +" : "");
        string Chips() => string.Join(" ", chips.Children.OfType<Button>().Select(chip => (string)chip.DataContext));
        Button Line(string item) => list.Children.OfType<Button>().First(line => Equals(line.DataContext, item));
        Button Chip(string item) => chips.Children.OfType<Button>().First(chip => Equals(chip.DataContext, item));

        w.Select("mute");
        window.UpdateLayout();
        string button = Titles();
        Check(button == "Position Layout States Text ID +" && more.IsVisible, "sections: a button's as before, … under them");
        Check(PanelSections.All.All(section => Loc.Complete(section + "Head")) && ControlCatalog.All.SelectMany(kind => kind.Card).All(section => PanelSections.All.Contains(section.Title)),
            "sections: every section of every kind has a place and a name");
        Click((Button)((Border)more).Child);
        Check(window.Customizing && !body.IsVisible && !behavior.IsVisible && Chips() == string.Join(" ", PanelSections.Usual) && list.Children.OfType<Button>().All(line => Equals(line.Tag, "on") == (line.DataContext is not "ObjectId")) &&
            At(card).Right == At(right).X - 12 && ((StackPanel)window.ControlPanel.FindName("ControlItems")).IsVisible, "sections: … shows all of them as a list, whatever is selected, the card beside the panel; the Object ID waits there");

        // Off, back, along
        Click(Line("Text"));
        Click(Chip("Behavior"));
        Check(!Chips().Contains("Text", StringComparison.Ordinal) && !Chips().Contains("Behavior", StringComparison.Ordinal) && AppSettings.Load(AppSettings.DefaultPath).SectionsHidden is ["Text", "Behavior"], "sections: a click takes one off, in the list or on the panel, saved at once");
        window.PlaceSection("Ids", 0);
        Rect layout = At(Chip("Layout"));
        Check(window.DropAt(new(layout.X + 40, layout.Y + 4)) == 2 && window.DropAt(new(layout.X + 40, layout.Bottom - 4)) == 3 && window.DropAt(new(space.ActualWidth / 2, 300)) is null, "sections: a dragged one lands before the one whose upper half it is over");
        Chip("States").Focus();
        Check(window.CustomizeKey(Key.Up, ModifierKeys.Control) && (FocusManager.GetFocusedElement(window) as Button)?.DataContext is "States" && window.CustomizeKey(Key.Escape, ModifierKeys.None) && !window.Customizing,
            "sections: the keyboard moves one, Esc closes the list");
        window.UpdateLayout();
        Check(Titles() == "ID Position Layout States" && body.IsVisible && chips.Children.Count == 0, "sections: the panel has the user's order without those taken off");

        // The values still follow the layer, wherever their section stands
        string Pair(string key) { var pair = (FieldPair)window.InspectorPanel.Sections.First(section => section.Key == key).Rows[0]; return $"{pair.LeftValue}, {pair.RightValue}"; }
        window.EditKey(Key.Right, ModifierKeys.None);
        Check(Pair("Position") == "113, 218" && Pair("Layout") == "172, 66" && w.Undo(), "sections: an arrow key moves the layer, its fields follow in their new place");
        window.TakeOffSection("Position");
        window.EditKey(Key.Right, ModifierKeys.None);
        Check(Titles() == "ID Layout States" && Pair("Layout") == "172, 66" && w.RectOf("mute").X == 113 && w.Undo(), "sections: without the position a layer still moves");
        w.SelectMany(["mute", "volume", "title"]);
        window.EditKey(Key.Right, ModifierKeys.None);
        Check(Titles() == "Layout Gaps" && w.Undo(), "sections: several layers keep the same choice");
        w.Select(null);
        Check(Titles() == "Background Panel Project", "sections: so does the screen");

        // Logic is not touched: there the panel is the button's behaviour and its record
        w.Select("mute");
        window.CustomizeSections(true);
        w.SetMode(EditorMode.Logic);
        window.UpdateLayout();
        Check(!window.Customizing && behavior.IsVisible && window.InspectorPanel.CodeShown && !more.IsVisible && !window.CommandOf("CustomizeSections").Can, "sections: Logic shows the behaviour whatever was taken off in Design");
        w.SetMode(EditorMode.Design);

        // Everything off, folded, from one to another, the reset
        foreach (string section in PanelSections.All) window.TakeOffSection(section);
        Check(Titles() == "" && more.IsVisible && window.InspectorPanel.Line == "Mute | Button · Home", "sections: with none left the name and … stay");
        var fold = (Button)((DockPanel)((DockPanel)right.Child).Children[0]).Children[0];
        Click(fold);
        window.CommandOf("CustomizeSections").Run();
        window.UpdateLayout();
        Check(right.ActualWidth == 276 && window.Customizing && Chips() == "", "sections: asked to be filled a folded panel opens");
        window.CustomizeTools(true);
        Check(window.Customizing && Part<TextBlock>("CustomizeTitle").Text == "Toolbar" && chips.Children.Count == 0 && body.IsVisible, "sections: from here straight to the toolbar");
        window.CustomizeSections(true);
        Click(fold);
        Check(!window.Customizing && right.ActualWidth == 36, "sections: folded away, the list goes too");
        window.CustomizeSections(true);
        window.ResetBars();
        Check(Chips() == "", "sections: Reset panels returns the places, not the sections");
        Click(Part<Button>("CustomizeReset"));
        window.CustomizeSections(false);
        Check(Titles() == button && AppSettings.Load(AppSettings.DefaultPath) is { SectionOrder.Count: 0, SectionsHidden.Count: 0 } && w.Document.Serialize() == untouched, "sections: the reset returns every section, the project is not touched");

        // 05-079: the Object ID, put there by the user, for every kind and the screen; only to be read
        window.CustomizeSections(true);
        Click(Line("ObjectId"));
        window.CustomizeSections(false);
        string Own() => window.InspectorPanel.Sections.SingleOrDefault(section => section.Key == "ObjectId")?.Rows is [FieldPair { LeftProperty: null, LeftKey: "", LeftName: "Object ID", LeftTip.Length: > 0 } pair] ? pair.LeftValue : "";
        string mute = $"{Titles()} {Own()}";
        w.Select("card");
        string shape = $"{Titles()} {Own()}";
        w.Select(null);
        Check(mute == "Position Layout States Text ID Object ID + 103" && shape == "Position Layout Appearance Fill Object ID 101" && Titles() == "Background Panel Project Object ID +" && Own() == "100" &&
            AppSettings.Load(AppSettings.DefaultPath).SectionOrder.Contains("ObjectId"), $"sections: the Object ID stands where the user put it ({mute}; {shape}; {Titles()} {Own()})");
        w.Select("mute");
        window.CustomizeSections(true);
        Click(Part<Button>("CustomizeReset"));
        window.CustomizeSections(false);
        Check(Titles() == button && Own() == "" && w.Document.Serialize() == untouched, "sections: the reset takes it off again");

        // The words
        window.CustomizeSections(true);
        Loc.Instance.Language = "ru";
        window.UpdateLayout();
        Check(Part<TextBlock>("CustomizeTitle").Text == "Инспектор" && Line("Layout").Content is StackPanel { Children: [TextBlock { Text: "Размеры" }] }, "sections: in Russian");
        Loc.Instance.Language = "en";
        window.CustomizeSections(false);
        window.Close();
    }

    private static (EditorWindow, AppSettings) FillingWindow(bool keep = false, IReadOnlyList<string>? tools = null)
    {
        var saved = AppSettings.Current;
        if (!keep)
        {
            saved.Panels.Clear();
            (saved.Toolbar, saved.SectionOrder, saved.SectionsHidden) = (tools is null ? null : [.. tools], [], []);
        }
        saved.ControlBarHidden = false;
        saved.Language = "en";
        var window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        ChangeDpi(window, 96);  // the sizes below are for 100 %; the other scales are CheckSeams' (05-053)
        window.UpdateLayout();
        return (window, saved);
    }
}
