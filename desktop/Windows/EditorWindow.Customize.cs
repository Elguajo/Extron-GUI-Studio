using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Extron.Studio.Core.Panels;

namespace Extron.Studio.Windows;

// Arranging the Control Panel (05-037), as Affinity's Customize Toolbar: the panel shows all its items as chips, a card
// lists what may stand there. An item is dragged onto the panel, along it or off it; a click adds or removes it, and the
// keyboard does the same. Design and Logic each have their own set, saved at once.
public partial class EditorWindow
{
    private string? chipsShown;  // what the chips and the list were made for
    private (Button From, string Item, bool OnBar, Point At)? barPress;
    private bool barDragging;

    public bool Customizing => CustomizeCard.Visibility == Visibility.Visible;

    // Public for the tests
    public void Customize(bool open)
    {
        if (open == Customizing || (open && (session.Trying || WelcomeOpen))) return;
        if (openField is not null) Surface.Focus();
        CancelBarDrag();
        CustomizeCard.Visibility = ControlChips.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        ControlItems.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        BarColors.IsOpen = ControlRest.IsOpen = false;
        chipsShown = null;
        if (open)
        {
            ShowCanvasOnly(false);
            settings.ControlBarHidden = false;
            ControlMore.Visibility = Visibility.Collapsed;
            CustomizeSearch.Text = "";
            UpdateControlBar();
            CustomizeSearch.Focus();
            return;
        }
        ControlChips.Children.Clear();
        CustomizeList.Children.Clear();
        barShown = [];  // laid out again: "…" was put away
        if (IsKeyboardFocusWithin) Surface.Focus();
        UpdateControlBar();
    }

    // Public for the tests, which have no mouse. The index counts the items as they stand now.
    public void PlaceOnBar(string item, int index) => SaveBar(ControlBar.Place(BarItems, item, index));
    public void TakeOffBar(string item) => SaveBar(ControlBar.Without(BarItems, item));

    private void SaveBar(IReadOnlyList<string> items)
    {
        string mode = session.Mode.ToString();
        // The usual set is not written down: it can then grow with a new version
        if (items.SequenceEqual(ControlBar.Sections(session.Mode))) settings.ControlBar.Remove(mode);
        else settings.ControlBar[mode] = [.. items];
        BarChanged();
    }

    private void BarChanged()
    {
        settings.Save();
        UpdateControlBar();
    }

    private void ShowChips()
    {
        var items = BarItems;
        string made = $"{session.Mode} {string.Join(' ', items)}";
        if (made == chipsShown || barDragging) return;
        chipsShown = made;
        var focus = FocusManager.GetFocusedElement(this) as Button;
        bool onBar = focus?.Parent == ControlChips;
        string? focused = onBar || focus?.Parent == CustomizeList ? ItemAt(focus!) : null;
        ControlChips.Children.Clear();
        foreach (string item in items)
        {
            var chip = new Button { Style = (Style)FindResource("BarChip"), Content = NamedIcon(item), Tag = item, ToolTip = Loc.Format("BarTakeOff", LabelOf(item)) };
            AutomationProperties.SetName(chip, LabelOf(item));
            Draggable(chip, item, onBar: true);
            ControlChips.Children.Add(chip);
        }
        ControlEmpty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        CustomizeTitle.Text = $"{Loc.T("ControlBar")} · {session.Mode}";
        CustomizeReset.IsEnabled = settings.ControlBar.ContainsKey(session.Mode.ToString());
        ShowBarList();
        // The same item keeps the keyboard, so that it can be moved on
        if (focused is not null)
            (onBar ? ControlChips : (Panel)CustomizeList).Children.OfType<Button>().FirstOrDefault(button => ItemAt(button) == focused)?.Focus();
    }

    // A chip has its item in Tag; a line of the list needs Tag for its tick
    private string ItemAt(Button button) => (string)(button.Parent == ControlChips ? button.Tag : button.DataContext);

    // While it is arranged an item says its name too, as in Affinity's dialog
    private StackPanel NamedIcon(string item)
    {
        var icon = BarIcon(IconOf(item));
        icon.Margin = new Thickness(0, 0, 7, 0);
        return new() { Orientation = Orientation.Horizontal, Children = { icon, new TextBlock { Text = LabelOf(item), VerticalAlignment = VerticalAlignment.Center } } };
    }

    // Every word typed has to be in the item's name or in its menu's, as in the command search
    private void ShowBarList()
    {
        if (!Customizing) return;
        CustomizeHint.Visibility = CustomizeSearch.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        var words = CustomizeSearch.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var items = BarItems;
        var all = ControlBar.Sections(session.Mode).Select(id => (Id: id, Path: Loc.T("BarSections")))
            .Concat(mainMenu.All().Where(item => item.Command.Id != "CustomizeBar" && commands.ContainsKey(item.Command.Id))
                .Select(item => (Id: ControlBar.CommandPrefix + item.Command.Id, item.Path)));
        CustomizeList.Children.Clear();
        foreach (var group in all.Where(item => words.All(word => $"{item.Path} {LabelOf(item.Id)}".Contains(word, StringComparison.CurrentCultureIgnoreCase))).GroupBy(item => item.Path))
        {
            CustomizeList.Children.Add(new TextBlock { Text = group.Key == "" ? "Studio" : group.Key, Foreground = (Brush)FindResource("Faint"), FontSize = 11.5, Margin = new Thickness(7, 8, 0, 2) });
            foreach (var (id, _) in group)
            {
                bool on = items.Contains(id);
                var line = new Button { Style = (Style)FindResource("BarLine"), Content = NamedIcon(id), DataContext = id, Tag = on ? "on" : null };
                AutomationProperties.SetName(line, LabelOf(id));
                AutomationProperties.SetItemStatus(line, on ? Loc.T("On") : Loc.T("Off"));
                Draggable(line, id, onBar: false);
                CustomizeList.Children.Add(line);
            }
        }
        if (CustomizeList.Children.Count == 0)
            CustomizeList.Children.Add(new TextBlock { Text = PaletteNothing.Text, Foreground = (Brush)FindResource("Dim"), Margin = new Thickness(7, 8, 0, 8) });
    }

    private void ToggleOnBar(string item)
    {
        if (BarItems.Contains(item)) TakeOffBar(item); else PlaceOnBar(item, BarItems.Count);
    }

    // ---------- Dragging ----------

    // The button holds the mouse from the press on, so the drag goes on over the canvas
    private void Draggable(Button button, string item, bool onBar)
    {
        button.Click += (_, _) => ToggleOnBar(item);
        button.PreviewMouseLeftButtonDown += (_, e) => barPress = (button, item, onBar, e.GetPosition(this));
        button.PreviewMouseMove += (_, e) =>
        {
            if (barPress is not { } press || press.From != button || e.LeftButton != MouseButtonState.Pressed) return;
            if (!barDragging && (e.GetPosition(this) - press.At).Length < DragThreshold) return;
            if (!barDragging && !button.IsMouseCaptured) return;
            barDragging = true;
            ShowBarDrag(item, e.GetPosition(TopRoot), e.GetPosition(ControlStrip), e.GetPosition(ControlChips));
        };
        button.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (!barDragging) { barPress = null; return; }
            e.Handled = true;  // no click
            int? index = OverStrip(e.GetPosition(ControlStrip)) ? BarIndexAt(e.GetPosition(ControlChips)) : null;
            CancelBarDrag();
            if (index is { } place) PlaceOnBar(item, place);
            else if (onBar) TakeOffBar(item);
        };
        button.LostMouseCapture += (_, _) => { if (barDragging) CancelBarDrag(); };
    }

    private bool OverStrip(Point at) => at.X >= 0 && at.X <= ControlStrip.ActualWidth && at.Y >= -8 && at.Y <= ControlStrip.ActualHeight + 8;

    private void ShowBarDrag(string item, Point at, Point onStrip, Point onChips)
    {
        DragGhostText.Text = LabelOf(item);
        DragGhost.Visibility = Visibility.Visible;
        System.Windows.Controls.Canvas.SetLeft(DragGhost, at.X + 10);
        System.Windows.Controls.Canvas.SetTop(DragGhost, at.Y + 8);
        bool over = OverStrip(onStrip);
        ControlMark.Visibility = over ? Visibility.Visible : Visibility.Collapsed;
        if (!over) return;
        int index = BarIndexAt(onChips);
        var chips = ControlChips.Children.OfType<Button>().ToList();
        var place = chips.Count == 0 ? new Point(0, 0)
            : index < chips.Count ? chips[index].TranslatePoint(new Point(-4, 0), ControlChips)
            : chips[^1].TranslatePoint(new Point(chips[^1].ActualWidth + 2, 0), ControlChips);
        ControlMark.Margin = new Thickness(Math.Max(0, place.X), place.Y + ControlChips.Margin.Top, 0, 0);
    }

    // Where an item let go at this point of the chips goes: before the chip whose left half it is over
    public int BarIndexAt(Point at)
    {
        var chips = ControlChips.Children.OfType<Button>().ToList();
        for (int i = 0; i < chips.Count; i++)
        {
            var corner = chips[i].TranslatePoint(new Point(), ControlChips);
            if (at.Y < corner.Y - 4) return i;  // the row above ends here
            if (at.Y <= corner.Y + chips[i].ActualHeight + 4 && at.X < corner.X + chips[i].ActualWidth / 2) return i;
        }
        return chips.Count;
    }

    private void CancelBarDrag()
    {
        var from = barPress?.From;
        barDragging = false;
        barPress = null;
        DragGhost.Visibility = ControlMark.Visibility = Visibility.Collapsed;
        if (from?.IsMouseCaptured == true) from.ReleaseMouseCapture();
    }

    // ---------- Keys ----------

    // Before the editor's own keys: Delete on an item takes it off the panel and must not reach the layers. Esc lets a
    // drag go, then closes the arranging. Public for the tests.
    public bool CustomizeKey(Key key, ModifierKeys modifiers)
    {
        if (!Customizing) return key == Key.Escape && openField is null && CloseBarList();
        if (barDragging) { if (key == Key.Escape) CancelBarDrag(); return true; }
        if (key == Key.Escape && modifiers == ModifierKeys.None && openField is null) { Customize(false); return true; }
        if (Keyboard.FocusedElement is not Button button) return false;
        bool chip = button.Parent == ControlChips;
        if (!chip && button.Parent != CustomizeList)
            // Done and Reset are pressed with the space bar, which is otherwise the hand
            return key == Key.Space && Under(button) && Press(button);
        string item = ItemAt(button);
        switch (key)
        {
            case Key.Enter or Key.Space: ToggleOnBar(item); return true;
            case Key.Delete or Key.Back: if (BarItems.Contains(item)) TakeOffBar(item); return true;
            case Key.Up or Key.Down or Key.Left or Key.Right:
                var row = (chip ? ControlChips : (Panel)CustomizeList).Children.OfType<Button>().ToList();
                bool on = key is Key.Down or Key.Right;
                int to = row.IndexOf(button) + (on ? 1 : -1);
                if (to < 0 || to >= row.Count) return true;
                if (chip && modifiers == ModifierKeys.Control) PlaceOnBar(item, on ? to + 1 : to);
                else row[to].Focus();
                return true;
            default: return false;
        }

        bool Under(Button of) => of == CustomizeDone || of == CustomizeReset;
        static bool Press(Button of) { of.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); return true; }
    }
}
