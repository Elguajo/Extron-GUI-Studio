using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;
using static Editor.Windows.PanelItems;

namespace Editor.Windows;

// All that the Control Panel knows of the window around it, beside what both panels ask for (IPanelHost)
internal interface IControlPanelHost : IPanelHost
{
    void RefreshPanel();
    void CommitGeometry(Action change);
    void OpenTargets(Button anchor, IReadOnlyList<string> sources);
}

// The Control Panel (05-037): a row under the top bar with what is asked for most often of the selection, as in
// Illustrator. Core/Panels/ControlBar.cs says which items stand there and when a section suits the selection; here they
// get their buttons and fields. The values are edited through the same fields as the right card's. An element of its own
// since 05-086; the window says when it is seen and lets the user arrange it (EditorWindow.Customize.cs).
public partial class ControlPanel : Card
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
        // Its line behind "…": the name, then the view. Made when it first goes there.
        public StackPanel? Held { get; set; }
        public double Width => content.DesiredSize.Width + (Line.Visibility == Visibility.Visible ? 17 : 0);
    }

    private const double MoreWidth = 28;
    private IControlPanelHost host = null!;
    private readonly Dictionary<string, BarItem> barItems = [];
    private List<BarItem> barShown = [];
    private IReadOnlyList<bool> barStays = [];
    private ControlBarModel bar = null!;

    private EditorSession session => host.Session;
    private AppSettings settings => host.Settings;
    private IReadOnlyDictionary<string, Command> commands => host.Commands;
    private InspectorModel inspector => host.Inspector;

    // The project's colours under the swatch that opened them; public for the tests
    public ButtonPopup BarColors { get; } = new() { Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true, VerticalOffset = 4 };

    public ControlPanel() => InitializeComponent();

    internal void Setup(IControlPanelHost of)
    {
        host = of;
        ControlClose.Click += (_, _) => host.Run(commands["ControlBar"]);
        SizeChanged += (_, e) => { if (e.WidthChanged) host.RefreshPanel(); };
        // The button stands at the window's right edge: the list ends where it does, not outside the window
        ControlRest.CustomPopupPlacementCallback = (list, button, _) => [new(new Point(button.Width - list.Width, button.Height + 4), PopupPrimaryAxis.Horizontal)];
        ControlMore.Click += (_, _) => ControlRest.OpenUnder(ControlMore);
    }

    // The colours lie over the list behind "…" and close first
    internal bool CloseList()
    {
        var open = BarColors.IsOpen ? BarColors : ControlRest.IsOpen ? ControlRest : null;
        if (open is null) return false;
        open.IsOpen = false;
        return true;
    }

    internal void CloseLists() => BarColors.IsOpen = ControlRest.IsOpen = false;

    // The words are in the controls: with another language they are made again
    internal void Relabel()
    {
        ControlRest.IsOpen = false;
        barItems.Clear();
        ControlItems.Children.Clear();
        ControlRestItems.Children.Clear();
        barStays = [];
        LayOutAgain();
    }

    internal void LayOutAgain() => barShown = [];

    internal IReadOnlyList<string> BarItems => ControlBar.Items(settings.ControlBar, session.Mode, id => commands.ContainsKey(id));

    // The items that suit the selection in their order; those in the row and those behind "…" (for tests)
    public IReadOnlyList<string> BarNow => [.. barShown.Select(item => item.Id)];
    public IReadOnlyList<string> BarShown => [.. barShown.Where((_, i) => barStays[i]).Select(item => item.Id)];
    public IReadOnlyList<string> BarHeld => [.. barShown.Where((_, i) => !barStays[i]).Select(item => item.Id)];
    public FrameworkElement BarContent(string item) => barItems[item].Content;

    internal bool Updating { get; private set; }

    // While the user arranges it, the window fills it with the items to drag instead
    internal void Update(Action? arrange)
    {
        Updating = true;
        try
        {
            bar = new(session);
            ControlClose.Visibility = CustomizeButton.Visibility = session.Trying ? Visibility.Collapsed : Visibility.Visible;
            CustomizeButton.Tag = arrange is null ? null : "on";
            ShowWho();
            if (arrange is null) ShowItems(); else arrange();
        }
        finally { Updating = false; }
    }

    // The page that runs in Try, where nothing else stands here. What is selected is named by the list and the right
    // panel, the sections start at the edge (05-045).
    private void ShowWho()
    {
        ControlWho.Visibility = session.Trying ? Visibility.Visible : Visibility.Collapsed;
        var screen = session.Screen(session.ActiveScreen);
        (ControlName.Text, ControlKindText.Text) = (screen.Name, Loc.Of(screen));
        ControlName.ToolTip = ControlName.Text;
    }

    private void ShowItems()
    {
        var items = session.Trying ? [] : BarItems.Where(id => ControlBar.CommandOf(id) is not null || bar.Shows(id)).Select(ItemOf).ToList();
        ControlEmpty.Visibility = !session.Trying && BarItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var item in items) item.Show();
        ShowKindWords(true);
        bool changed = !items.SequenceEqual(barShown);
        if (changed)
        {
            BarColors.IsOpen = false;  // they were for a field of what was selected
            barShown = items;
            // Measured where they get the window's font: a new one in the row, one from behind "…" there
            Line(ControlItems, [.. items.Where(item => item.View.Parent != item.Held || item.Held is null).Select(item => item.View)]);
            Line(ControlRestItems, [.. items.Where(item => item.Held is { } held && item.View.Parent == held).Select(item => item.Held!)]);
        }
        for (int i = 0; i < items.Count; i++)
            items[i].Line.Visibility = i == 0 || (items[i].IsCommand && items[i - 1].IsCommand) ? Visibility.Collapsed : Visibility.Visible;
        // The nested type captions need their visibility applied before measuring the compact row.
        var byKind = items.Find(item => item.Id == "kinds");
        if (byKind is not null) UpdateLayout();
        if (ActualWidth <= 0) { barStays = [.. items.Select(_ => true)]; PlaceItems(); return; }
        var free = new Size(double.PositiveInfinity, double.PositiveInfinity);
        // Measure the changed sections themselves. Updating layout here also lays out the inspector and layer list
        // before the window has finished responding to the selection.
        foreach (var item in items)
        {
            item.Content.InvalidateMeasure();
            item.Content.Measure(free);
        }
        double room = ActualWidth - Padding.Left - Padding.Right
            - (CustomizeButton.Visibility == Visibility.Visible ? 2 * MoreWidth : 0);
        if (byKind is not null && items.Sum(item => item.Width) > room)
        {
            ShowKindWords(false);
            UpdateLayout();
            byKind.Content.Measure(free);
        }
        var stays = ControlBar.Fit([.. items.Select(item => item.Width)], [.. items.Select(item => bar.Need(item.Id))], room, MoreWidth);
        // Nothing stands before the first one that fits, so nothing is there to part it from (05-057)
        if (items.Where((_, i) => stays[i]).FirstOrDefault() is { } first) first.Line.Visibility = Visibility.Collapsed;
        if (!changed && stays.SequenceEqual(barStays)) return;
        barStays = stays;
        PlaceItems();
    }

    // What fits stands in the row, the rest behind "…", one under another with its name
    private void PlaceItems()
    {
        List<UIElement> stay = [], rest = [];
        for (int i = 0; i < barShown.Count; i++)
        {
            var item = barShown[i];
            item.Line.Opacity = barStays[i] ? 1 : 0;
            if (barStays[i]) { stay.Add(item.View); continue; }
            item.Held ??= new StackPanel
            {
                Orientation = Orientation.Horizontal, MinHeight = 36,
                Children = { new TextBlock { Text = item.Label, FontSize = 12, Width = 130, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }.Themed(TextBlock.ForegroundProperty, "Dim") }
            };
            if (item.View.Parent != item.Held)
            {
                (item.View.Parent as Panel)?.Children.Remove(item.View);
                item.Held.Children.Add(item.View);
            }
            rest.Add(item.Held);
        }
        Line(ControlItems, stay);
        Line(ControlRestItems, rest);
        bool more = barStays.Contains(false);
        ControlMore.Visibility = more ? Visibility.Visible : Visibility.Collapsed;
        if (!more) ControlRest.IsOpen = false;
    }

    // These stand in the panel in this order. The others stay in it unseen: WPF applies the styles and the theme of all
    // that is inside an item each time it is put into the window, and that took most of a click on another layer (05-019).
    private static void Line(Panel panel, IReadOnlyList<UIElement> shown)
    {
        int at = 0;
        foreach (var one in shown)
        {
            int index = panel.Children.IndexOf(one);
            if (index < at)
            {
                if (index >= 0) { panel.Children.RemoveAt(index); at--; }
                else (((FrameworkElement)one).Parent as Panel)?.Children.Remove(one);
                panel.Children.Insert(at, one);
                index = at;
            }
            one.Visibility = Visibility.Visible;
            at = index + 1;
        }
        foreach (UIElement one in panel.Children) if (!shown.Contains(one)) one.Visibility = Visibility.Collapsed;
    }

    // While layers are dragged. The field says one layer's place; for several it says what they share now.
    internal void ShowGeometry(PixelRect rect, Func<IReadOnlyList<PixelRect>> selected)
    {
        if (!barShown.Any(item => item.Id == "geometry")) return;
        if (session.Selected.Count > 1)
        {
            var rects = selected();
            Share("X", one => one.X);
            Share("Y", one => one.Y);
            Share("W", one => one.Width);
            Share("H", one => one.Height);
            return;

            void Share(string field, Func<PixelRect, double> side) => barFields[field].Text = rects.Select(side).Distinct().ToList() is [var shared] ? Number(shared) : "—";
        }
        foreach (var (field, value) in new[] { ("X", rect.X), ("Y", rect.Y), ("W", rect.Width), ("H", rect.Height) }) barFields[field].Text = Number(value);
    }

    // ---------- What an item is made of ----------

    private readonly Dictionary<string, TextBox> barFields = [];  // the four of the geometry

    private BarItem ItemOf(string id)
    {
        if (barItems.TryGetValue(id, out var known)) return known;
        var content = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var show = ControlBar.CommandOf(id) is { } command ? CommandContent(content, commands[command]) : SectionContent(id, content);
        var item = new BarItem(id, LabelOf(id, commands), content, show);
        item.Line.Themed(Border.BackgroundProperty, "Line2");
        item.View.Children.Add(item.Line);
        item.View.Children.Add(content);
        AutomationProperties.SetName(content, item.Label);
        return barItems[id] = item;
    }

    private Action SectionContent(string id, StackPanel to) => id switch
    {
        "kinds" => KindsContent(to),
        "similar" => SimilarContent(to),
        "fill" => FillContent(to),
        "text" => TextContent(to),
        "font" => ValueField(to, "IconFontSize", Loc.T("Bar.font"), 34, () => "font.size"),
        "radius" => ValueField(to, "IconRadius", Loc.T("Bar.radius"), 34, () => "native.radius"),
        "range" => ValueField(to, "IconMin", Loc.T("MinKey"), 44, () => "min") + ValueField(to, "IconMax", Loc.T("MaxKey"), 44, () => "max"),
        // By the selection, then by the page or popup, side by side as in GUI Designer (05-057)
        "align" => AlignContent(to),
        "toscreen" => IconCommands(to, "ScreenLeft", "ScreenHorizontalCenter", "ScreenRight", "ScreenTop", "ScreenVerticalCenter", "ScreenBottom"),
        "gap" => GapContent(to),
        "same" => SameContent(to),
        "geometry" => GeometryContent(to),
        "order" => IconCommands(to, "BringToFront", "BringForward", "SendBackward", "SendToBack"),
        "behavior" => BehaviorContent(to),
        "connect" => ConnectContent(to),
        "map" => IconCommands(to, "ArrangeScreens"),
        "id" when ControlBar.EditedNumber is { } number => ValueField(to, "ID", number.Label, 48, () => number.Path),
        "ids" => IdsContent(to),
        _ => throw new InvalidOperationException("Unknown toolbar section")
    };

    // The numbers of what is selected, or of the screen: a click copies one
    private Action IdsContent(StackPanel to)
    {
        string? Id(NumberRule rule) => session.Selection is null ? Inspector.At(session.Screen(session.ActiveScreen).Page, rule.Path)?.ToJsonString() : bar.Text(rule.Path);
        var buttons = ProjectSetup.Current.Numbers.Select(rule => (Rule: rule, Button: BarButton(to, "", () => { if (Id(rule) is { } id) host.CopyText(id); }))).ToList();
        return () =>
        {
            foreach (var (rule, button) in buttons)
            {
                button.Visibility = Id(rule) is null ? Visibility.Collapsed : Visibility.Visible;
                button.Content = $"{rule.Label} {Id(rule)}";
                Tell(button, Loc.Format("CopyValueTip", rule.Label));
            }
        };
    }

    private Button BarButton(StackPanel to, object content, Action click)
    {
        var button = new Button { Style = (Style)FindResource("BarButton"), Content = content };
        // A field still being typed into is applied first: these buttons do not take the focus from it
        button.Click += (_, _) => { host.Fields.Finish(); click(); host.RefreshPanel(); };
        to.Children.Add(button);
        return button;
    }

    private Geometry Glyph(string key) => (Geometry)FindResource(key);
    private System.Windows.Shapes.Path BarIcon(string icon) => Icon(this, icon);
    private static string Number(double value) => Pixels.Text(value);

    private Action CommandContent(StackPanel to, Command command)
    {
        var button = BarButton(to, BarIcon(IconOf(command.Id)), () => host.Run(command));
        return () =>
        {
            button.IsEnabled = command.Can;
            button.Tag = command.On?.Invoke() == true ? "on" : null;
            Tell(button, command.Text, command.Keys);
        };
    }

    private Action IconCommands(StackPanel to, params string[] ids)
    {
        Action show = () => { };
        foreach (string id in ids) show += CommandContent(to, commands[id]);
        return show;
    }

    // A field like the right card's; "—": the layers differ.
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
            if (host.Fields.IsTyping(box)) return;  // being typed into
            string at = path();
            box.Tag = session.CanEdit ? at : null;
            FieldEditor.SetDrags(frame, session.CanAlign ? at : null);  // a locked layer keeps its place
            box.Text = (read is null ? bar.Text(at) : read()) ?? "—";
            Tell(box, tip());
            frame.ToolTip = box.ToolTip;
        };
    }

    // A colour: the swatch opens the project's colours, beside it the hex to type
    private Action ColorField(StackPanel to, Func<string> tip, Func<string> path)
    {
        var swatch = new Border { Style = (Style)FindResource("SwatchBox"), Margin = new Thickness(0) };
        var button = new Button
        {
            Style = (Style)FindResource("BarButton"), Content = swatch, MinWidth = 24, Padding = new Thickness(4, 0, 4, 0), Margin = new Thickness(to.Children.Count == 0 ? 0 : 4, 0, 0, 0)
        };
        button.Click += (_, _) => { host.Fields.Finish(); OpenColors(button, path()); };
        to.Children.Add(button);
        Swatch? Now() => Inspector.Color(bar.Text(path()));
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
        catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException) { Dialog.Ask(Window.GetWindow(this), Loc.T("InvalidProperty"), ex.Message, Loc.T("Ok")); }
        host.RefreshPanel();
    }

    // Also under a swatch of the right panel (05-063)
    internal void OpenColors(Button anchor, string field)
    {
        var colors = new WrapPanel { Width = 8 * 26 };
        foreach (string hex in new ControlBarModel(session).ProjectColors())
        {
            if (Inspector.Color(hex) is not { } color) continue;
            var swatch = new Border { Style = (Style)FindResource("SwatchBox"), Width = 20, Height = 20, Margin = new Thickness(0), Background = color.Brush };
            var button = new Button { Style = (Style)FindResource("BarButton"), Content = swatch, Width = 26, MinWidth = 26, Height = 26, Padding = new Thickness(2) };
            Tell(button, hex);
            button.Click += (_, _) => { BarColors.IsOpen = false; SetOnBar(field, hex); };
            colors.Children.Add(button);
        }
        var card = new Border { Style = (Style)FindResource("MenuCard"), Padding = new Thickness(6), Child = colors };
        BarColors.Child = card;
        // Under a swatch near the window's right edge the list ends at that edge, not outside
        card.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var root = (FrameworkElement)Window.GetWindow(this).Content;
        BarColors.HorizontalOffset = Math.Min(0, root.ActualWidth - 8 - anchor.TranslatePoint(new Point(), root).X - card.DesiredSize.Width);
        BarColors.OpenUnder(anchor);
    }

    // ---------- The sections ----------

    // Nothing selected (05-063): what stands on the screen, by kind. A click selects all of a kind, and the panel then
    // changes them together. The screen's own properties are on the right card.
    private Action KindsContent(StackPanel to)
    {
        kindWords.Clear();
        TextBlock Word(Panel at, string colour, double left = 0)
        {
            var word = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(left, 0, 0, 0) }.Themed(TextBlock.ForegroundProperty, colour);
            at.Children.Add(word);
            return word;
        }
        var lead = Word(to, "Dim");
        lead.Margin = new Thickness(0, 0, 6, 0);
        kindWords.Add(lead);
        Action<int> Pick(string icon, string word, string? kind)
        {
            var picture = BarIcon(icon);
            picture.VerticalAlignment = VerticalAlignment.Center;
            var content = new StackPanel { Orientation = Orientation.Horizontal, Children = { picture } };
            var button = BarButton(to, content, () => session.SelectAll(kind));
            var (name, count) = (Word(content, "Text", 6), Word(content, "Dim", 6));
            name.Text = Loc.T(word);
            kindWords.Add(name);
            return many =>
            {
                button.Visibility = many > 0 ? Visibility.Visible : Visibility.Collapsed;
                count.Text = Number(many);
                Tell(button, $"{Loc.T("Bar.kinds")}: {name.Text} · {many} · {session.Screen(session.ActiveScreen).Name}");
            };
        }
        var all = Pick("IconSelectAll", "KindsAll", null);
        var kinds = ControlCatalog.All.Select(kind => (kind.Key, Show: Pick("Icon" + kind.Title, "Kinds." + kind.Key, kind.Key))).ToList();
        return () =>
        {
            var there = bar.Kinds;
            lead.Text = Loc.T(bar.LayerCount == 0 ? "KindsNone" : "KindsLead");
            all(there is [var only] && only.Count == bar.LayerCount ? 0 : bar.LayerCount);  // one kind is all there is: said once
            foreach (var (key, show) in kinds) show(there.FirstOrDefault(kind => kind.Kind.Key == key).Count);
        };
    }

    // The words of the kinds. They leave a narrow panel first: a picture and a number still say what a click selects.
    private readonly List<TextBlock> kindWords = [];

    private void ShowKindWords(bool shown)
    {
        foreach (var word in kindWords) word.Visibility = shown || bar.LayerCount == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // Where the kinds stood with nothing selected (05-068): from one layer to all that look like it, with their number, as
    // a kind has. Dimmed without a number when there are no others, so that the sections after it keep their places.
    private Action SimilarContent(StackPanel to)
    {
        var picture = BarIcon("IconSelectSimilar");
        picture.VerticalAlignment = VerticalAlignment.Center;
        var count = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) }.Themed(TextBlock.ForegroundProperty, "Dim");
        var button = BarButton(to, new StackPanel { Orientation = Orientation.Horizontal, Children = { picture, count } }, () => commands["SelectSimilar"].Run());
        return () =>
        {
            button.IsEnabled = bar.MoreSimilar;
            count.Visibility = bar.MoreSimilar ? Visibility.Visible : Visibility.Collapsed;
            count.Text = Number(bar.SimilarCount);
            Tell(button, commands["SelectSimilar"].Text, bar.MoreSimilar ? commands["SelectSimilar"].Keys : "",
                bar.MoreSimilar ? $" · {bar.SimilarCount} · {session.Screen(session.ActiveScreen).Name}" : $" · {Loc.T("SimilarNone")}");
        };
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
        ValueField(to, "IconLabel", () => Loc.T("Bar.text"), 130, () => "text", null, out _);

    // The key object stands before the buttons that go by it (05-136)
    private Action AlignContent(StackPanel to)
    {
        var name = new TextBlock { MaxWidth = 110, Margin = new(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var key = BarButton(to, new StackPanel { Orientation = Orientation.Horizontal, Children = { BarIcon("IconKeyObject"), name } },
            () => { if (session.KeyObject is { } one) session.ToggleKeyObject(one); });
        key.Tag = "on";
        var show = IconCommands(to, "AlignLeft", "AlignHorizontalCenter", "AlignRight", "AlignTop", "AlignVerticalCenter", "AlignBottom");
        return () =>
        {
            key.Visibility = session.KeyObject is null ? Visibility.Collapsed : Visibility.Visible;
            name.Text = session.Layer(session.KeyObject)?.Name ?? "";
            Tell(key, Loc.Format("KeyObjectTip", name.Text));
            show();
        };
    }

    // As GUI Designer's toolbar (05-057): equal, more, less, none; beside them the gap itself, which it does not show
    private Action GapContent(StackPanel to)
    {
        Action Axis(LayerAxis axis, string icon, string field, string tip)
        {
            string[] steps = ["GapMore" + axis, "GapLess" + axis];
            var show = IconCommands(to, ["Space" + axis, .. steps, "GapNone" + axis]);
            var buttons = to.Children.OfType<Button>().ToList()[^3..^1];
            show += () => { foreach (var (button, id) in buttons.Zip(steps)) Tell(button, commands[id].Text, commands[id].Keys, $" · {Loc.T("GapStepTip")}", teaches: true); };
            return show + ValueField(to, icon, $"{Loc.T("SpacingHead")}: {Loc.T(tip)}", 34, () => field, () => Inspector.GapText(session.SelectionGap(axis)));
        }
        return Axis(LayerAxis.Horizontal, "IconGapX", InspectorModel.GapX, "GapXKey") + Axis(LayerAxis.Vertical, "IconGapY", InspectorModel.GapY, "GapYKey");
    }

    private Action SameContent(StackPanel to)
    {
        Button Same(string icon, LayerAxis axis) => BarButton(to, BarIcon(icon), () => host.CommitGeometry(() => session.MatchSelection(axis)));
        var (width, height) = (Same("IconSameWidth", LayerAxis.Horizontal), Same("IconSameHeight", LayerAxis.Vertical));
        return () =>
        {
            string first = session.Layer(session.SizeSample)?.Name ?? "";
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
            string text = (entry.SourceName is { } from ? $"{from} · " : "") + EditorWindow.Describe(entry.Step);
            var button = new Button
            {
                Style = (Style)FindResource("BarButton"), MaxWidth = 220, DataContext = new BehaviorRow(text, entry.Source, entry.LinkKey),
                Content = new TextBlock { Text = text + (entry.LinkKey is null ? "" : " ▾"), TextTrimming = TextTrimming.CharacterEllipsis }
            };
            Tell(button, text);
            button.Click += host.OpenBehavior;
            to.Children.Add(button);
        }
        if (state.Behavior.Count == 0)
            to.Children.Add(new TextBlock { Text = Loc.T(state.Hint.ToString()), VerticalAlignment = VerticalAlignment.Center }.Themed(TextBlock.ForegroundProperty, "Dim"));
        else if (state.Behavior.Count > most)
        {
            // The right card has them all
            var rest = new TextBlock { Text = $"+{state.Behavior.Count - most}", Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }.Themed(TextBlock.ForegroundProperty, "Dim");
            Tell(rest, string.Join('\n', state.Behavior.Skip(most).Select(entry => (entry.SourceName is { } from ? $"{from} · " : "") + EditorWindow.Describe(entry.Step))));
            to.Children.Add(rest);
        }
    };

    private Action ConnectContent(StackPanel to)
    {
        Button add = null!;
        add = BarButton(to, BarIcon("IconLink"), () =>
        {
            if (session.LinkSources is not { Count: > 0 } sources) return;
            host.OpenTargets(add, sources);
        });
        return () => Tell(add, Loc.T("Bar.connect"));
    }

}
