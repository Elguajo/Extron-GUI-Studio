using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Extron.Studio.Core;
using Extron.Studio.Core.Panels;

namespace Extron.Studio.Windows;

// The Control Panel (05-037): a row under the top bar with what is asked for most often of the selection, as in
// Illustrator. Core/Panels/ControlBar.cs says which items stand there and when a section suits the selection; here they
// get their buttons and fields. The values are edited through the same fields as the right card's.
public partial class EditorWindow
{
    // An item as it stands on the panel. Its controls are made once and then only change their values. Show gives them
    // the selection's; Label is the item's name in the list.
    private sealed class BarItem(string id, string label, StackPanel content, Action show)
    {
        public string Id => id;
        public string Label => label;
        public StackPanel Content => content;
        public Action Show => show;
        public bool IsCommand => ControlBar.CommandOf(id) is not null;
        // The line on the left keeps sections apart; commands in a row have none
        public Border Line { get; } = new() { Width = 1, Height = 20, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        public StackPanel View { get; } = new() { Orientation = Orientation.Horizontal };
        public double Width => content.DesiredSize.Width + (Line.Visibility == Visibility.Visible ? 17 : 0);
    }

    private const double MoreWidth = 28;
    private readonly Dictionary<string, BarItem> barItems = [];
    private List<BarItem> barShown = [];
    private IReadOnlyList<bool> barStays = [];
    private ControlBarModel bar = null!;
    private string barState = ControlBarModel.States[0];
    private bool alignToScreen, updatingBar;

    // The project's colours under the swatch that opened them; public for the tests
    public ButtonPopup BarColors { get; } = new() { Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true, VerticalOffset = 4 };

    // The list a button of the panel opened last (for tests)
    public ContextMenu? BarMenu { get; private set; }

    private void SetupControlBar()
    {
        SetupCustomize();
        CustomizeButton.Click += (_, _) => Customize(!ArrangingBar);
        ControlClose.Click += (_, _) => RunFromMenu(commands["ControlBar"]);
        ControlBack.Click += (_, _) => RunFromMenu(commands["ControlBar"]);
        CustomizeDone.Click += (_, _) => Customize(false);
        CustomizeReset.Click += (_, _) => filling?.Reset();
        CustomizeSearch.TextChanged += (_, _) => ShowBarList();
        ControlStrip.SizeChanged += (_, e) => { if (e.HeightChanged) PlaceSides(); if (e.WidthChanged) UpdateControlBar(); };
        // The button stands at the window's right edge: the list ends where it does, not outside the window
        ControlRest.CustomPopupPlacementCallback = (list, button, _) => [new(new Point(button.Width - list.Width, button.Height + 4), PopupPrimaryAxis.Horizontal)];
        ControlMore.Click += (_, _) => ControlRest.OpenUnder(ControlMore);
    }

    // The colours lie over the list behind "…" and close first
    private bool CloseBarList()
    {
        var open = BarColors.IsOpen ? BarColors : ControlRest.IsOpen ? ControlRest : null;
        if (open is null) return false;
        open.IsOpen = false;
        return true;
    }

    // The words are in the controls: with another language they are made again
    private void LabelControlBar()
    {
        ControlRest.IsOpen = false;
        barItems.Clear();
        barShown = [];
        barStays = [];
        fillingShown = null;
        UpdateControlBar();
    }

    private void ShowControlBar(bool shown)
    {
        settings.ControlBarHidden = !shown;
        settings.Save();
        if (!shown && ArrangingBar) Customize(false);
        UpdateControlBar();
    }

    private IReadOnlyList<string> BarItems => ControlBar.Items(settings.ControlBar, session.Mode, id => commands.ContainsKey(id));

    // The items that suit the selection in their order; those in the row and those behind "…" (for tests)
    public IReadOnlyList<string> BarNow => [.. barShown.Select(item => item.Id)];
    public IReadOnlyList<string> BarShown => [.. barShown.Where((_, i) => barStays[i]).Select(item => item.Id)];
    public IReadOnlyList<string> BarHeld => [.. barShown.Where((_, i) => !barStays[i]).Select(item => item.Id)];
    public FrameworkElement BarContent(string item) => barItems[item].Content;

    private void UpdateControlBar()
    {
        if (session is null || updatingBar) return;
        bool shown = !settings.ControlBarHidden && !canvasOnly && !WelcomeOpen;
        ControlBack.Visibility = settings.ControlBarHidden && !session.Trying && !WelcomeOpen ? Visibility.Visible : Visibility.Collapsed;
        if (shown != (ControlStrip.Visibility == Visibility.Visible))
        {
            ControlStrip.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            PlaceSides();  // they reach as high as it does
        }
        // The toolbar and the properties are of Design alone and go with the canvas alone
        if (Customizing && (ArrangingBar ? !shown || session.Trying : canvasOnly || WelcomeOpen || !session.CanEdit)) Customize(false);
        if (!shown) { BarColors.IsOpen = ControlRest.IsOpen = false; return; }
        updatingBar = true;
        try
        {
            bar = new(session);
            ControlClose.Visibility = CustomizeButton.Visibility = session.Trying ? Visibility.Collapsed : Visibility.Visible;
            CustomizeButton.Tag = ArrangingBar ? "on" : null;
            ShowWho();
            if (ArrangingBar) ShowFilling(barFilling);
            else ShowItems();
        }
        finally { updatingBar = false; }
    }

    // The page that runs in Try, where nothing else stands here. What is selected is named by the list and the right
    // panel, the sections start at the edge (05-045).
    private void ShowWho()
    {
        ControlWho.Visibility = session.Trying ? Visibility.Visible : Visibility.Collapsed;
        var screen = session.Screen(session.ActiveScreen);
        (ControlName.Text, ControlKindText.Text) = (screen.Name, Loc.T("Screen." + screen.Kind));
        ControlName.ToolTip = ControlName.Text;
    }

    private void ShowItems()
    {
        var items = session.Trying ? [] : BarItems.Where(id => ControlBar.CommandOf(id) is not null || bar.Shows(id)).Select(ItemOf).ToList();
        ControlEmpty.Visibility = !session.Trying && BarItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var item in items) item.Show();
        bool changed = !items.SequenceEqual(barShown);
        if (changed)
        {
            BarColors.IsOpen = false;  // they were for a field of what was selected
            foreach (var item in barShown.Concat(items)) (item.View.Parent as Panel)?.Children.Remove(item.View);
            ControlItems.Children.Clear();
            // Measured where they get the window's font
            foreach (var item in items) ControlItems.Children.Add(item.View);
            barShown = items;
        }
        for (int i = 0; i < items.Count; i++)
            items[i].Line.Visibility = i == 0 || (items[i].IsCommand && items[i - 1].IsCommand) ? Visibility.Collapsed : Visibility.Visible;
        // A word that just changed deep inside does not make its section measure anew by itself: the old width would send
        // it behind "…" for nothing
        ControlStrip.UpdateLayout();
        if (ControlStrip.ActualWidth <= 0) { barStays = [.. items.Select(_ => true)]; return; }
        var free = new Size(double.PositiveInfinity, double.PositiveInfinity);
        foreach (var item in items) item.Content.Measure(free);
        double room = ControlStrip.ActualWidth - ControlStrip.Padding.Left - ControlStrip.Padding.Right
            - (CustomizeButton.Visibility == Visibility.Visible ? 2 * MoreWidth : 0);
        var stays = ControlBar.Fit([.. items.Select(item => item.Width)], [.. items.Select(item => bar.Need(item.Id))], room, MoreWidth);
        if (!changed && stays.SequenceEqual(barStays)) return;
        barStays = stays;
        PlaceItems();
    }

    // What fits stands in the row, the rest behind "…", one under another with its name
    private void PlaceItems()
    {
        foreach (var item in barShown) (item.View.Parent as Panel)?.Children.Remove(item.View);
        ControlItems.Children.Clear();
        ControlRestItems.Children.Clear();
        for (int i = 0; i < barShown.Count; i++)
        {
            var item = barShown[i];
            item.Line.Opacity = barStays[i] ? 1 : 0;
            if (barStays[i]) { ControlItems.Children.Add(item.View); continue; }
            var name = new TextBlock { Text = item.Label, FontSize = 12, Width = 130, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }.Themed(TextBlock.ForegroundProperty, "Dim");
            ControlRestItems.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, MinHeight = 36, Children = { name, item.View } });
        }
        bool more = barStays.Contains(false);
        ControlMore.Visibility = more ? Visibility.Visible : Visibility.Collapsed;
        if (!more) ControlRest.IsOpen = false;
    }

    // While layers are dragged. The field says one layer's place; for several it says what they share, and that moves
    // along with their frame.
    private void ShowBarGeometry(PixelRect rect)
    {
        if (!barShown.Any(item => item.Id == "geometry")) return;
        if (session.Selected.Count > 1)
        {
            var from = session.SelectionBounds!.Value;
            Shift("X", rect.X - from.X);
            Shift("Y", rect.Y - from.Y);
            return;
        }
        foreach (var (field, value) in new[] { ("X", rect.X), ("Y", rect.Y), ("W", rect.Width), ("H", rect.Height) }) barFields[field].Text = Number(value);

        void Shift(string field, int by) { if (int.TryParse(bar.Text(field), out int at)) barFields[field].Text = Number(at + by); }
    }

    // ---------- What an item is made of ----------

    private readonly Dictionary<string, TextBox> barFields = [];  // the four of the geometry

    private BarItem ItemOf(string id)
    {
        if (barItems.TryGetValue(id, out var known)) return known;
        var content = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var show = ControlBar.CommandOf(id) is { } command ? CommandContent(content, commands[command]) : SectionContent(id, content);
        var item = new BarItem(id, LabelOf(id), content, show);
        item.Line.Themed(Border.BackgroundProperty, "Line2");
        item.View.Children.Add(item.Line);
        item.View.Children.Add(content);
        AutomationProperties.SetName(content, item.Label);
        return barItems[id] = item;
    }

    private string LabelOf(string id) => ControlBar.CommandOf(id) is { } command ? commands[command].Text
        : Loc.T(arrangeGroups.ContainsKey(id) ? id : PanelSections.All.Contains(id) ? id + "Head" : "Bar." + id);

    private Action SectionContent(string id, StackPanel to) => id switch
    {
        "screen" => ScreenContent(to),
        "state" => StateContent(to),
        "fill" => FillContent(to),
        "text" => TextContent(to),
        "font" => ValueField(to, "IconFontSize", Loc.T("Bar.font"), 34, () => "font.size"),
        "radius" => ValueField(to, "IconRadius", Loc.T("Bar.radius"), 34, () => "native.radius"),
        "range" => ValueField(to, "IconMin", Loc.T("MinKey"), 44, () => "min") + ValueField(to, "IconMax", Loc.T("MaxKey"), 44, () => "max"),
        "align" => AlignContent(to),
        "gap" => GapContent(to),
        "same" => SameContent(to),
        "geometry" => GeometryContent(to),
        "id" => ValueField(to, "ID", "Control ID", 48, () => "controlId"),
        "order" => IconCommands(to, "BringToFront", "BringForward", "SendBackward", "SendToBack"),
        "behavior" => BehaviorContent(to),
        "connect" => ConnectContent(to),
        _ => IdsContent(to)
    };

    private Button BarButton(StackPanel to, object content, Action click)
    {
        var button = new Button { Style = (Style)FindResource("BarButton"), Content = content };
        // A field still being typed into is applied first: these buttons do not take the focus from it
        button.Click += (_, _) => { if (openField is not null) Surface.Focus(); click(); UpdateControlBar(); };
        to.Children.Add(button);
        return button;
    }

    // The pictures that are not called after their item
    private static readonly Dictionary<string, string> IconNames = new()
    {
        ["DuplicateAction"] = "Copy", ["DottedGrid"] = "Dots", ["OfflinePage"] = "Offline", ["MakeStartPage"] = "Home", ["StartScreen"] = "Home", ["CustomizeBar"] = "Customize", ["CustomizeTools"] = "Customize", ["CustomizeSections"] = "Customize",
        ["screen"] = "Page", ["state"] = "StateNormal", ["fill"] = "Colors", ["text"] = "Label", ["font"] = "FontSize", ["radius"] = "Radius", ["range"] = "Range",
        ["align"] = "AlignLeft", ["gap"] = "GapX", ["same"] = "SameWidth", ["geometry"] = "Geometry", ["id"] = "Ids", ["order"] = "BringToFront",
        ["behavior"] = "Logic", ["connect"] = "Link", ["ids"] = "Ids"
    };

    // "ExportCommand" has IconExport, "AddButton" the tool's own. Public for the tests: every item has one.
    public string IconOf(string item)
    {
        string id = ControlBar.CommandOf(item) ?? (arrangeGroups.TryGetValue(item, out var group) ? group.Commands[0].Id : item);
        if (IconNames.TryGetValue(id, out var name)) return "Icon" + name;
        if (id.EndsWith("Command", StringComparison.Ordinal)) id = id[..^"Command".Length];
        return "Icon" + (id.StartsWith("Add", StringComparison.Ordinal) ? id[3..] : id);
    }

    private System.Windows.Shapes.Path BarIcon(string icon)
    {
        var path = new System.Windows.Shapes.Path { Style = (Style)FindResource("Icon"), Data = Glyph(icon) };
        path.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground")
            { RelativeSource = new(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Button), 1) });
        return path;
    }

    private static void Tell(FrameworkElement element, string tip)
    {
        element.ToolTip = tip;
        AutomationProperties.SetName(element, tip);
    }

    private Action CommandContent(StackPanel to, Command command)
    {
        var button = BarButton(to, BarIcon(IconOf(command.Id)), () => RunFromMenu(command));
        return () =>
        {
            button.IsEnabled = command.Can;
            button.Tag = command.On?.Invoke() == true ? "on" : null;
            Tell(button, command.Label);
        };
    }

    private Action IconCommands(StackPanel to, params string[] ids)
    {
        Action show = () => { };
        foreach (string id in ids) show += CommandContent(to, commands[id]);
        return show;
    }

    // A field like the right card's; its path may change with the state chosen. "—": the layers differ.
    private Action ValueField(StackPanel to, string key, string tip, double width, Func<string> path, Func<string?>? read = null) =>
        ValueField(to, key, () => tip, width, path, read, out _);

    private Action ValueField(StackPanel to, string key, Func<string> tip, double width, Func<string> path, Func<string?>? read, out TextBox field)
    {
        var box = new TextBox { Style = (Style)FindResource("EditValue"), Width = width };
        var row = new DockPanel();
        // X, Y, W, H and ID are signs already; the rest has a picture
        if (key.StartsWith("Icon", StringComparison.Ordinal))
            row.Children.Add(new System.Windows.Shapes.Path { Style = (Style)FindResource("Icon"), Data = Glyph(key), StrokeThickness = 1.4, Margin = new Thickness(-2, 0, 6, 0) }
                .Themed(System.Windows.Shapes.Shape.StrokeProperty, "Dim"));
        else if (key != "") row.Children.Add(new TextBlock { Style = (Style)FindResource("FieldKey"), Text = key });
        row.Children.Add(box);
        var frame = new Border { Style = (Style)FindResource("Field"), Child = row, Margin = new Thickness(to.Children.Count == 0 ? 0 : 4, 0, 0, 0) };
        to.Children.Add(frame);
        field = box;
        return () =>
        {
            if (openField?.Box == box) return;  // being typed into
            string at = path();
            box.Tag = session.CanEdit ? at : null;
            box.Text = (read is null ? bar.Text(at) : read()) ?? "—";
            Tell(box, tip());
            frame.ToolTip = box.ToolTip;
        };
    }

    // A colour: the swatch opens the project's colours, beside it the hex to type
    private Action ColorField(StackPanel to, Func<string> tip, Func<string> path, Func<string?>? read = null)
    {
        var swatch = new Border { Style = (Style)FindResource("SwatchBox"), Margin = new Thickness(0) };
        var button = new Button
        {
            Style = (Style)FindResource("BarButton"), Content = swatch, MinWidth = 24, Padding = new Thickness(4, 0, 4, 0), Margin = new Thickness(to.Children.Count == 0 ? 0 : 4, 0, 0, 0)
        };
        button.Click += (_, _) => { if (openField is not null) Surface.Focus(); OpenColors(button, path()); };
        to.Children.Add(button);
        Swatch? Now() => Inspector.Color(read is null ? bar.Text(path()) : read());
        var show = ValueField(to, "", tip, 62, path, () => Now()?.EditValue, out _);
        return () =>
        {
            swatch.Background = Now()?.Brush;
            button.IsEnabled = session.CanEdit;
            Tell(button, $"{tip()} · {Loc.T("ProjectColorsTip")}");
            show();
        };
    }

    // Public for the tests: what a click on a colour of the project does
    public void SetOnBar(string field, string value)
    {
        if (inspector.Begin(field, "") is not { } edit) return;
        try { inspector.Apply(edit, value); }
        catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException) { Dialog.Ask(this, Loc.T("InvalidProperty"), ex.Message, Loc.T("Ok")); }
        UpdateControlBar();
    }

    private void OpenColors(Button anchor, string field)
    {
        var colors = new WrapPanel { Width = 8 * 26 };
        foreach (string hex in bar.ProjectColors())
        {
            if (Inspector.Color(hex) is not { } color) continue;
            var swatch = new Border { Style = (Style)FindResource("SwatchBox"), Width = 20, Height = 20, Margin = new Thickness(0), Background = color.Brush };
            var button = new Button { Style = (Style)FindResource("BarButton"), Content = swatch, Width = 26, MinWidth = 26, Height = 26, Padding = new Thickness(2) };
            Tell(button, hex);
            button.Click += (_, _) => { BarColors.IsOpen = false; SetOnBar(field, hex); };
            colors.Children.Add(button);
        }
        BarColors.Child = new Border { Style = (Style)FindResource("MenuCard"), Padding = new Thickness(6), Child = colors };
        BarColors.OpenUnder(anchor);
    }

    // ---------- The sections ----------

    // The start page and Offline Page are set in the menu and at the panel's name on the right (05-039)
    private Action ScreenContent(StackPanel to) =>
        ColorField(to, () => Loc.T("BackgroundHead"), () => "background", () => session.Screen(session.ActiveScreen).Background ?? "#FFFFFF");

    private Action StateContent(StackPanel to)
    {
        var buttons = ControlBarModel.States.Select(role => (Role: role, Button: BarButton(to, BarIcon("IconState" + char.ToUpperInvariant(role[0]) + role[1..]), () => barState = role))).ToList();
        string Name(string role) => bar.Text($"states.{role}.name") ?? char.ToUpperInvariant(role[0]) + role[1..];
        Action show = () =>
        {
            foreach (var (role, button) in buttons)
            {
                button.Tag = role == barState ? "on" : null;
                Tell(button, $"{Loc.T("Bar.state")}: {Name(role)}");
            }
        };
        return show + ColorField(to, () => Loc.Format("StateFillTip", Name(barState)), () => $"states.{barState}.fill")
            + ColorField(to, () => Loc.Format("StateTextTip", Name(barState)), () => $"states.{barState}.textColor");
    }

    // The kinds have different colours: their fields are made when a kind first comes
    private Action FillContent(StackPanel to)
    {
        var kinds = new Dictionary<string, (StackPanel Row, Action Show)>();
        return () =>
        {
            string kind = bar.SharedKind!;
            var colors = bar.Colors();
            // A stroke's colour says nothing without its width, and the right card has neither while the width is zero
            bool stroke = bar.Has("native.thickness");
            string key = kind + stroke + string.Concat(colors.Select(color => " " + color.Path));
            if (!kinds.TryGetValue(key, out var fields))
            {
                fields = (new StackPanel { Orientation = Orientation.Horizontal }, () => { });
                foreach (var color in colors) fields.Show += ColorField(fields.Row, () => Loc.T(color.Word), () => color.Path);
                if (stroke) fields.Show += ValueField(fields.Row, "IconThickness", Loc.T("ThicknessKey"), 28, () => "native.thickness");
                kinds[key] = fields;
                to.Children.Add(fields.Row);
            }
            foreach (var other in kinds.Values) other.Row.Visibility = other.Row == fields.Row ? Visibility.Visible : Visibility.Collapsed;
            fields.Show();
        };
    }

    private Action TextContent(StackPanel to) =>
        ValueField(to, "IconLabel", () => Loc.T("Bar.text"), 130, () => bar.Kind is { HasStates: true } ? $"states.{barState}.text" : "text", null, out _);

    // What Align goes by, for the menu and the keys too. Only while the panel says so: a setting nobody sees would
    // send layers across the screen for no visible reason.
    private bool AlignsToScreen => alignToScreen && session.Selected.Count > 1 && barShown.Any(item => item.Id == "align");

    private Action AlignContent(StackPanel to)
    {
        var icons = IconCommands(to, "AlignLeft", "AlignHorizontalCenter", "AlignRight", "AlignTop", "AlignVerticalCenter", "AlignBottom");
        Button by = null!;
        var (selection, screenIcon) = (BarIcon("IconSelectAll"), BarIcon("IconToScreen"));
        var choice = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { selection, screenIcon, new TextBlock { Text = "▾", FontSize = 10, Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center } }
        };
        by = BarButton(to, choice, () =>
        {
            var menu = BarMenu = Menu(by);
            foreach (bool screen in new[] { false, true })
                Item(menu, Loc.T(screen ? "AlignToScreen" : "AlignToSelection") + (alignToScreen == screen ? "  ✓" : ""), () => { alignToScreen = screen; UpdateControlBar(); });
            menu.IsOpen = true;
        });
        return icons + (() =>
        {
            by.Visibility = bar.Many ? Visibility.Visible : Visibility.Collapsed;
            selection.Visibility = alignToScreen ? Visibility.Collapsed : Visibility.Visible;
            screenIcon.Visibility = alignToScreen ? Visibility.Visible : Visibility.Collapsed;
            Tell(by, $"{Loc.T("AlignToTip")} · {Loc.T(alignToScreen ? "AlignToScreen" : "AlignToSelection")}");
        });
    }

    private Action GapContent(StackPanel to)
    {
        Action Gap(string arrow, string tip, string field, LayerAxis axis) =>
            ValueField(to, arrow, $"{Loc.T("SpacingHead")}: {Loc.T(tip)}", 34, () => field, () => Inspector.GapText(session.SelectionGap(axis)));
        return IconCommands(to, "SpaceHorizontal", "SpaceVertical") + Gap("IconGapX", "GapXKey", InspectorModel.GapX, LayerAxis.Horizontal)
            + Gap("IconGapY", "GapYKey", InspectorModel.GapY, LayerAxis.Vertical);
    }

    private Action SameContent(StackPanel to)
    {
        Button Same(string icon, LayerAxis axis) => BarButton(to, BarIcon(icon), () => CommitGeometry(() => session.MatchSelection(axis)));
        var (width, height) = (Same("IconSameWidth", LayerAxis.Horizontal), Same("IconSameHeight", LayerAxis.Vertical));
        return () =>
        {
            string first = session.Layer(session.Selected[0])?.Name ?? "";
            Tell(width, Loc.Format("SameWidthTip", first));
            Tell(height, Loc.Format("SameHeightTip", first));
            width.IsEnabled = height.IsEnabled = session.CanMatch;
        };
    }

    private Action GeometryContent(StackPanel to)
    {
        Action show = () => { };
        foreach (string field in new[] { "X", "Y", "W", "H" })
        {
            show += ValueField(to, field, () => bar.Many ? Loc.Format("EveryLayerTip", field) : field, 38, () => field, null, out var box);
            barFields[field] = box;
        }
        return show;
    }

    private Action BehaviorContent(StackPanel to) => () =>
    {
        const int most = 3;
        var state = inspector.Read();
        to.Children.Clear();
        foreach (var entry in state.Behavior.Take(most))
        {
            string text = (entry.SourceName is { } from ? $"{from} · " : "") + Describe(entry.Step);
            var button = new Button
            {
                Style = (Style)FindResource("BarButton"), MaxWidth = 220, DataContext = new BehaviorRow(text, entry.Source, entry.LinkKey),
                Content = new TextBlock { Text = text + (entry.LinkKey is null ? "" : " ▾"), TextTrimming = TextTrimming.CharacterEllipsis }
            };
            Tell(button, text);
            button.Click += BehaviorClick;
            to.Children.Add(button);
        }
        if (state.Behavior.Count == 0)
            to.Children.Add(new TextBlock { Text = Loc.T(state.Hint.ToString()), VerticalAlignment = VerticalAlignment.Center }.Themed(TextBlock.ForegroundProperty, "Dim"));
        else if (state.Behavior.Count > most)
        {
            // The right card has them all
            var rest = new TextBlock { Text = $"+{state.Behavior.Count - most}", Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }.Themed(TextBlock.ForegroundProperty, "Dim");
            Tell(rest, string.Join('\n', state.Behavior.Skip(most).Select(entry => (entry.SourceName is { } from ? $"{from} · " : "") + Describe(entry.Step))));
            to.Children.Add(rest);
        }
    };

    private Action ConnectContent(StackPanel to)
    {
        Button add = null!;
        add = BarButton(to, BarIcon("IconLink"), () =>
        {
            if (session.Selection is not { } source) return;
            var menu = BarMenu = Menu(add);
            foreach (var screen in session.Screens.Where(screen => screen.Kind != ScreenKind.Offline))
                Item(menu, $"{screen.Name} · {Loc.T("Screen." + screen.Kind)}", () => session.CreateLink(source, screen.Key));
            menu.IsOpen = true;
        });
        return () => Tell(add, Loc.T("Bar.connect"));
    }

    private Action IdsContent(StackPanel to)
    {
        string? Id(string field) => session.Selection is null
            ? (field == "objectId" ? session.Screen(session.ActiveScreen).Page["objectId"]?.ToJsonString() : null) : bar.Text(field);
        Button Copied(string field) => BarButton(to, "", () => { if (Id(field) is { } id) Copy(id); });
        var (own, control) = (Copied("objectId"), Copied("controlId"));
        return () =>
        {
            foreach (var (button, field, name) in new[] { (own, "objectId", "Object ID"), (control, "controlId", "Control ID") })
            {
                button.Visibility = Id(field) is null ? Visibility.Collapsed : Visibility.Visible;
                button.Content = $"{name} {Id(field)}";
                Tell(button, Loc.Format("CopyValueTip", name));
            }
        };
    }
}
