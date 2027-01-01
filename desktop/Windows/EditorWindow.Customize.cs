using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Editor.Core.Panels;

namespace Editor.Windows;

// Filling the Control Panel (05-037), the vertical toolbar and the properties panel (05-046), as Illustrator's All Tools and
// Affinity's Customize Toolbar: a card lists what may stand there. An item is dragged onto the panel, along it or off it;
// a click adds or removes it, and the keyboard does the same. All is saved at once.
public partial class EditorWindow
{
    // One of the three. Host holds a button for each item that stands there, with the item in DataContext.
    private sealed class Filling
    {
        public required Func<string> Title { get; init; }
        public required string Hint { get; init; }
        public required string Search { get; init; }
        public required string ResetTip { get; init; }
        public required FrameworkElement Area { get; init; }  // letting go over it puts the item there
        public required Panel Host { get; init; }
        public required Border Mark { get; init; }
        public Func<bool> Column { get; init; } = () => true;  // one under another, not in rows
        public required Func<IReadOnlyList<string>> Items { get; init; }
        public required Action<IReadOnlyList<string>> Save { get; init; }
        public required Func<IEnumerable<(string Id, string Path)>> All { get; init; }
        public required Func<bool> Changed { get; init; }
        public required Action Reset { get; init; }
        public required Action Open { get; init; }  // brings the panel itself back
        public required Action<IReadOnlyList<string>> Make { get; init; }
        public required Action Show { get; init; }
    }

    private Filling barFilling = null!, toolFilling = null!, sectionFilling = null!;
    private Filling? filling;
    private string? fillingShown;  // what the items and the list were made for
    private (Button From, string Item, bool Placed, Point At)? barPress;
    private bool barDragging;

    public bool Customizing => filling is not null;
    private bool ArrangingBar => Customizing && filling == barFilling;
    private bool ArrangingTools => Customizing && filling == toolFilling;
    private bool ArrangingSections => Customizing && filling == sectionFilling;

    private void SetupCustomize()
    {
        IEnumerable<(string, string)> Commands() => mainMenu.All()
            .Where(item => item.Command.Id is not ("CustomizeBar" or "CustomizeTools" or "CustomizeSections") && commands.ContainsKey(item.Command.Id))
            .Select(item => (ControlBar.CommandPrefix + item.Command.Id, item.Path));
        barFilling = new()
        {
            Title = () => $"{Loc.T("ControlBar")} · {session.Mode}", Hint = "BarHint", Search = "BarSearch", ResetTip = "BarResetTip",
            Area = ControlStrip, Host = ControlStrip.ControlChips, Mark = ControlStrip.ControlMark, Column = () => false,
            Items = () => ControlStrip.BarItems, Save = SaveBar, All = () => ControlBar.Sections(session.Mode).Select(id => (id, Loc.T("BarSections"))).Concat(Commands()),
            Changed = () => settings.ControlBar.ContainsKey(session.Mode.ToString()),
            Reset = () => { settings.ControlBar.Remove(session.Mode.ToString()); BarChanged(); },
            Open = () => { settings.ControlBarHidden = false; ControlStrip.ControlMore.Visibility = Visibility.Collapsed; },
            Make = items => { MakeChips(ControlStrip.ControlChips, items); ControlStrip.ControlEmpty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed; },
            Show = UpdateControlBar
        };
        void SaveTools(IReadOnlyList<string>? items)
        {
            // The usual set is not written down: it can then grow with a new version
            settings.Toolbar = items is null || items.SequenceEqual(Toolbar.Usual) ? null : [.. items];
            settings.Save();
            ShowArrange();
        }
        toolFilling = new()
        {
            Title = () => Loc.T("ArrangeBar"), Hint = "ToolsHint", Search = "ToolsSearch", ResetTip = "ToolsResetTip",
            Area = ArrangeBar, Host = ArrangeTools, Mark = ToolMark, Column = () => !LayoutOf(ArrangeBar).Wide,
            Items = () => ToolItems, Save = SaveTools, All = () => Toolbar.Groups.Select(id => (id, Loc.T("ToolGroups"))).Concat(Commands().Where(item => Toolbar.All.Contains(item.Item1))),
            Changed = () => settings.Toolbar is not null, Reset = () => SaveTools(null),
            Open = () => { if (LayoutOf(ArrangeBar).Hidden) SetArrange(LayoutOf(ArrangeBar) with { Hidden = false }); },
            Make = MakeTools, Show = ShowArrange
        };
        void SaveSections(IReadOnlyList<string> items)
        {
            (settings.SectionOrder, settings.SectionsHidden) = PanelSections.Saved(items);
            settings.Save();
            ShowInspector();
        }
        sectionFilling = new()
        {
            Title = () => Loc.T("InspectorBar"), Hint = "SectionsHint", Search = "SectionsSearch", ResetTip = "SectionsResetTip",
            Area = RightPanel, Host = InspectorCard.SectionChips, Mark = InspectorCard.SectionMark,
            Items = () => InspectorCard.SectionItems, Save = SaveSections, All = () => PanelSections.All.Select(id => (id, Loc.T("BarSections"))),
            Changed = () => settings.SectionOrder.Count + settings.SectionsHidden.Count > 0, Reset = () => SaveSections(PanelSections.Usual),
            Open = () => SeeSide(RightPanel, true),
            Make = items => MakeChips(InspectorCard.SectionChips, items), Show = ShowInspector
        };
    }

    // Public for the tests: every item has a picture
    public string IconOf(string item) => PanelItems.IconOf(item);
    private string LabelOf(string item) => PanelItems.LabelOf(item, commands);

    // Public for the tests
    public void Customize(bool open) => Customize(open ? barFilling : null);
    public void CustomizeTools(bool open) { if (!open || session.CanEdit) Customize(open ? toolFilling : null); }
    public void CustomizeSections(bool open) { if (!open || session.CanEdit) Customize(open ? sectionFilling : null); }

    private void Customize(Filling? what)
    {
        if (what == filling || (what is not null && (session.Trying || WelcomeOpen))) return;
        fields.Finish();
        CancelBarDrag();
        var before = filling;
        filling = null;
        if (before is not null)
        {
            // Another one may be next: this one shows its fields and tools again
            ControlStrip.ControlChips.Children.Clear();
            InspectorCard.SectionChips.Children.Clear();
            if (before == barFilling) ControlStrip.LayOutAgain();  // laid out again: "…" was put away
        }
        if (what is not null) ShowCanvasOnly(false);
        filling = what;
        fillingShown = null;
        CustomizeCard.Visibility = what is null ? Visibility.Collapsed : Visibility.Visible;
        ControlStrip.ControlChips.Visibility = ArrangingBar ? Visibility.Visible : Visibility.Collapsed;
        ControlStrip.ControlItems.Visibility = ArrangingBar ? Visibility.Collapsed : Visibility.Visible;
        ControlStrip.CloseLists();
        before?.Show();
        if (what is null)
        {
            CustomizeList.Children.Clear();
            if (IsKeyboardFocusWithin) Surface.Focus();
            UpdateControlBar();
            return;
        }
        what.Open();
        CustomizeSearch.Text = "";
        UpdateControlBar();
        what.Show();
        PlaceCustomize();
        CustomizeSearch.Focus();
    }

    // Beside the panel it fills, on the side of the canvas; for the Control Panel under its button
    private void PlaceCustomize()
    {
        const double gap = 12;
        Card? panel = ArrangingTools ? ArrangeBar : ArrangingSections ? RightPanel : null;
        bool free = panel is not null && (panel == ArrangeBar ? ArrangeFree : Floating(panel));
        var side = panel is null ? DockSide.Right : panel == ArrangeBar ? ArrangeSide : SideOf(panel);
        double edge = Docked(side) + ArrangeInset(side);
        if (free)
        {
            edge = panel!.Margin.Left + panel.ActualWidth;
            side = edge + 2 * gap + CustomizeCard.Width > Workspace.ActualWidth - Docked(DockSide.Right) ? DockSide.Right : DockSide.Left;
            if (side == DockSide.Right) edge = Workspace.ActualWidth - panel.Margin.Left;
        }
        bool left = side == DockSide.Left;
        CustomizeCard.HorizontalAlignment = left ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        CustomizeCard.Margin = new(left ? edge + gap : 0, gap, left ? 0 : edge + gap, gap);
    }

    // Public for the tests, which have no mouse. The index counts the items as they stand now.
    public void PlaceOnBar(string item, int index) => Place(barFilling, item, index);
    public void TakeOffBar(string item) => TakeOff(barFilling, item);
    public void PlaceTool(string item, int index) => Place(toolFilling, item, index);
    public void TakeOffTool(string item) => TakeOff(toolFilling, item);
    public void PlaceSection(string item, int index) => Place(sectionFilling, item, index);
    public void TakeOffSection(string item) => TakeOff(sectionFilling, item);

    private static void Place(Filling to, string item, int index) => to.Save(ControlBar.Place(to.Items(), item, index));
    private static void TakeOff(Filling from, string item) => from.Save(ControlBar.Without(from.Items(), item));

    private void SaveBar(IReadOnlyList<string> items)
    {
        string mode = session.Mode.ToString();
        // The usual set is not written down: it can then grow with a new version
        if (items.SequenceEqual(ControlBar.Usual(session.Mode))) settings.ControlBar.Remove(mode);
        else settings.ControlBar[mode] = [.. items];
        BarChanged();
    }

    private void BarChanged()
    {
        settings.Save();
        UpdateControlBar();
    }

    // The items where they stand and the list, made once for what they show
    private void ShowFilling(Filling of)
    {
        if (filling != of || barDragging) return;
        var items = of.Items();
        string made = $"{of.Title()} {Loc.Instance.Language} {of.Column()} {string.Join(' ', items)}";
        if (made == fillingShown) return;
        fillingShown = made;
        CustomizeTitle.Text = of.Title();
        CustomizeText.Text = Loc.T(of.Hint);
        CustomizeHint.Text = Loc.T(of.Search);
        AutomationProperties.SetName(CustomizeSearch, CustomizeHint.Text);
        CustomizeReset.ToolTip = Loc.T(of.ResetTip);
        CustomizeReset.IsEnabled = of.Changed();
        // The same item keeps the keyboard, so that it can be moved on
        var focus = FocusManager.GetFocusedElement(this) as Button;
        var place = focus?.Parent == of.Host ? of.Host : focus?.Parent == CustomizeList ? CustomizeList : null;
        string? focused = place is null ? null : ItemAt(focus!);
        of.Make(items);
        ShowBarList();
        if (focused is null || place!.Children.OfType<Button>().FirstOrDefault(button => ItemAt(button) == focused) is not { } same) return;
        // Focus() does nothing while another window takes the keyboard: the window remembers the item by itself (05-130)
        FocusManager.SetFocusedElement(this, same);
        same.Focus();
    }

    private void MakeChips(Panel host, IReadOnlyList<string> items)
    {
        host.Children.Clear();
        bool column = host == InspectorCard.SectionChips;  // as wide as the panel, nothing to the right of them
        foreach (string item in items)
        {
            var chip = new Button { Style = (Style)FindResource("BarChip"), Content = NamedIcon(item), DataContext = item, ToolTip = Loc.Format("BarTakeOff", LabelOf(item)) };
            if (column) chip.Margin = new Thickness(0, 0, 0, 4);
            AutomationProperties.SetName(chip, LabelOf(item));
            Draggable(chip, item, placed: true);
            host.Children.Add(chip);
        }
    }


    private static string ItemAt(Button button) => (string)button.DataContext;

    // While it is arranged an item says its name too, as in Affinity's dialog
    private StackPanel NamedIcon(string item)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal };
        // A section of the properties panel has its title alone, as there
        if (!ArrangingSections)
        {
            var icon = PanelItems.Icon(this, IconOf(item));
            icon.Margin = new Thickness(0, 0, 7, 0);
            line.Children.Add(icon);
        }
        line.Children.Add(new TextBlock { Text = LabelOf(item), VerticalAlignment = VerticalAlignment.Center });
        return line;
    }

    // Every word typed has to be in the item's name or in its menu's, as in the command search
    private void ShowBarList()
    {
        if (filling is not { } of) return;
        CustomizeHint.Visibility = CustomizeSearch.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        var words = CustomizeSearch.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var items = of.Items();
        var all = of.All();
        CustomizeList.Children.Clear();
        foreach (var group in all.Where(item => words.All(word => $"{item.Path} {LabelOf(item.Id)}".Contains(word, StringComparison.CurrentCultureIgnoreCase))).GroupBy(item => item.Path))
        {
            CustomizeList.Children.Add(new TextBlock { Text = group.Key == "" ? Loc.T("GeneralTab") : group.Key, FontSize = 12, Margin = new Thickness(8, 8, 0, 4) }.Themed(TextBlock.ForegroundProperty, "Dim"));
            foreach (var (id, _) in group)
            {
                bool on = items.Contains(id);
                var line = new Button { Style = (Style)FindResource("BarLine"), Content = NamedIcon(id), DataContext = id, Tag = on ? "on" : null };
                AutomationProperties.SetName(line, LabelOf(id));
                AutomationProperties.SetItemStatus(line, on ? Loc.T("On") : Loc.T("Off"));
                Draggable(line, id, placed: false);
                CustomizeList.Children.Add(line);
            }
        }
        if (CustomizeList.Children.Count == 0)
            CustomizeList.Children.Add(new TextBlock { Text = PaletteNothing.Text, Margin = new Thickness(7, 8, 0, 8) }.Themed(TextBlock.ForegroundProperty, "Dim"));
    }

    private void ToggleOnBar(string item)
    {
        if (filling is not { } of) return;
        if (of.Items().Contains(item)) TakeOff(of, item); else Place(of, item, of.Items().Count);
    }

    // ---------- Dragging ----------

    // The button holds the mouse from the press on, so the drag goes on over the canvas
    private void Draggable(Button button, string item, bool placed)
    {
        button.Click += (_, _) => ToggleOnBar(item);
        button.PreviewMouseLeftButtonDown += (_, e) => barPress = (button, item, placed, e.GetPosition(this));
        button.PreviewMouseMove += (_, e) =>
        {
            if (barPress is not { } press || press.From != button || e.LeftButton != MouseButtonState.Pressed) return;
            if (!barDragging && (e.GetPosition(this) - press.At).Length < DragThreshold) return;
            if (!barDragging && !button.IsMouseCaptured) return;
            barDragging = true;
            ShowBarDrag(item, Pointer(TopRoot), Pointer(Workspace));
        };
        button.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (!barDragging) { barPress = null; return; }
            e.Handled = true;  // no click
            int? index = DropAt(Pointer(Workspace));
            var of = filling;
            CancelBarDrag();
            if (of is null) return;
            if (index is { } place) Place(of, item, place);
            else if (placed) TakeOff(of, item);
        };
        button.LostMouseCapture += (_, _) => { if (barDragging) CancelBarDrag(); };
    }

    private void ShowBarDrag(string item, Point at, Point inWorkspace)
    {
        DragGhostText.Text = LabelOf(item);
        DragGhost.Visibility = Visibility.Visible;
        System.Windows.Controls.Canvas.SetLeft(DragGhost, at.X + 10);
        System.Windows.Controls.Canvas.SetTop(DragGhost, at.Y + 8);
        ShowMark(DropAt(inWorkspace));
    }

    // The place of an item let go at this point of the workspace; null: not over the panel. Public for the tests.
    public int? DropAt(Point at)
    {
        if (filling is not { } of) return null;
        var room = PlaceOf(of.Area);
        room.Inflate(8, 8);
        return room.Contains(at) ? IndexAt(of, Across(Workspace, at, of.Host)) : null;
    }

    public int BarIndexAt(Point at) => IndexAt(barFilling, at);

    // Before the item whose upper half it is over; where they stand in rows, whose left half
    private static int IndexAt(Filling of, Point at)
    {
        var placed = of.Host.Children.OfType<Button>().ToList();
        bool column = of.Column();
        for (int i = 0; i < placed.Count; i++)
        {
            var corner = placed[i].TranslatePoint(new Point(), of.Host);
            if (column ? at.Y < corner.Y + placed[i].ActualHeight / 2
                : at.Y < corner.Y - 1 || (at.Y <= corner.Y + placed[i].ActualHeight + 1 && at.X < corner.X + placed[i].ActualWidth / 2)) return i;
        }
        return placed.Count;
    }

    // The line where the item will stand
    private void ShowMark(int? index)
    {
        foreach (var one in new[] { ControlStrip.ControlMark, ToolMark, InspectorCard.SectionMark }) one.Visibility = Visibility.Collapsed;
        if (index is not { } at || filling is not { } of) return;
        var placed = of.Host.Children.OfType<Button>().ToList();
        bool column = of.Column(), last = at >= placed.Count;
        var beside = placed.Count == 0 ? null : placed[last ? ^1 : at];
        var corner = (beside ?? (UIElement)of.Host).TranslatePoint(new Point(), (UIElement)of.Mark.Parent);
        var size = beside?.RenderSize ?? new Size(column ? of.Host.ActualWidth : 2, column ? 2 : 28);
        (of.Mark.Width, of.Mark.Height) = column ? (size.Width, 2.0) : (2.0, size.Height);
        double shift = beside is null ? 0 : last ? (column ? size.Height : size.Width) : -2;
        of.Mark.Margin = new Thickness(Math.Max(0, corner.X + (column ? 0 : shift)), Math.Max(0, corner.Y + (column ? shift : 0)), 0, 0);
        of.Mark.Visibility = Visibility.Visible;
    }

    private void CancelBarDrag()
    {
        var from = barPress?.From;
        barDragging = false;
        barPress = null;
        DragGhost.Visibility = Visibility.Collapsed;
        ShowMark(null);
        if (from?.IsMouseCaptured == true) from.ReleaseMouseCapture();
    }

    // ---------- Keys ----------

    // Before the editor's own keys: Delete on an item takes it off the panel and must not reach the layers. Esc lets a
    // drag go, then closes the arranging. Public for the tests.
    public bool CustomizeKey(Key key, ModifierKeys modifiers)
    {
        if (filling is not { } of) return key == Key.Escape && !fields.Typing && ControlStrip.CloseList();
        if (barDragging) { if (key == Key.Escape) CancelBarDrag(); return true; }
        if (key == Key.Escape && modifiers == ModifierKeys.None && !fields.Typing) { Customize(false); return true; }
        // Another window may just have taken the keyboard: then the item this one remembers, as ShowFilling does (05-130)
        if ((Keyboard.FocusedElement ?? FocusManager.GetFocusedElement(this)) is not Button button) return false;
        bool chip = button.Parent == of.Host;
        if (!chip && button.Parent != CustomizeList)
            // Done and Reset are pressed with the space bar, which is otherwise the hand
            return key == Key.Space && Under(button) && Press(button);
        string item = ItemAt(button);
        switch (key)
        {
            case Key.Enter or Key.Space: ToggleOnBar(item); return true;
            case Key.Delete or Key.Back: if (of.Items().Contains(item)) TakeOff(of, item); return true;
            case Key.Up or Key.Down or Key.Left or Key.Right:
                var row = ((Panel)button.Parent).Children.OfType<Button>().ToList();
                bool on = key is Key.Down or Key.Right;
                int to = row.IndexOf(button) + (on ? 1 : -1);
                if (to < 0 || to >= row.Count) return true;
                if (chip && modifiers == ModifierKeys.Control) Place(of, item, on ? to + 1 : to);
                else row[to].Focus();
                return true;
            default: return false;
        }

        bool Under(Button one) => one == CustomizeDone || one == CustomizeReset;
        static bool Press(Button one) { one.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); return true; }
    }
}
