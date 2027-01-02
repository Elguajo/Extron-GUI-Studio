using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;

namespace Editor.Windows;

// What the Control Panel and the inspector ask of the window around them. The session, the settings and the model change
// with the shown tab, so they are asked for each time.
internal interface IPanelHost
{
    EditorSession Session { get; }
    AppSettings Settings { get; }
    InspectorModel Inspector { get; }  // the fields of both panels are edited through it
    FieldEditor Fields { get; }  // the typing in a field, the same in both
    IReadOnlyDictionary<string, Command> Commands { get; }
    void Run(Command command);
    void OpenBehavior(object sender, RoutedEventArgs e);
    void CopyText(string text);
}

internal interface IInspectorHost : IPanelHost
{
    string PanelModel { get; }
    void OpenColors(Button swatch, string field);
    void ArrangeSections();
}

// The properties of what is selected, in Logic its code (panels.js renderProps of PopkaStudio). Inspector.cs says which
// sections a selection has. An element of its own since 05-089. The window keeps the card it stands in and tells when to show
// it again. The typing in its fields is the same as in the Control Panel (FieldEditor.cs).
public partial class InspectorPanel : Border
{
    private sealed record InspectorLayout(string Key, ObservableCollection<InspectorSectionSlot> Slots, ItemsControl View);
    private const int InspectorCacheLimit = 8;
    private readonly List<InspectorLayout> propertyLayouts = [];
    private readonly List<InspectorLayout> codeLayouts = [];
    private IInspectorHost host = null!;

    private EditorSession session => host.Session;
    private AppSettings settings => host.Settings;
    private InspectorModel inspector => host.Inspector;

    public InspectorPanel() => InitializeComponent();

    internal void Setup(IInspectorHost of) => host = of;

    internal void EditName()
    {
        PropsTitle.Focus();
        PropsTitle.SelectAll();
    }

    // InspectorModel says what the panel holds, here it gets its icons, words and fields. In Try the card is
    // hidden. With nothing selected it shows the screen and the project, as
    // Figma's right panel shows the page (a departure from PopkaStudio, which shows the head alone).
    internal void Update(bool presets, bool arranging)
    {
        var state = inspector.Read();
        Visibility = Show(inspector.Shown && !presets);
        switch (state)
        {
            case { Subject: InspectorSubject.Layers }:
                // How many, the frame around them and, for buttons, their states
                PropsIcon.Data = Glyph("IconGroup");
                string many = Loc.Format("SelectedLayers", state.Count);
                PropsTitle.Text = state.Group ?? many;
                PropsKind.Text = state.Group is null ? state.Screen.Name : $"{many} · {state.Screen.Name}";
                ShowProperties(Inspector.Group(state.Bounds!.Value, session.SelectionGap(LayerAxis.Horizontal), session.SelectionGap(LayerAxis.Vertical), new(session), session.SelectionLocked, Turn()));
                ShowCode([], []);
                BehaviorTitle.Text = Loc.T("BehaviorHead");
                break;
            case { Layer: { } layer }:
                PropsIcon.Data = Glyph(PanelItems.IconOfKind(layer.Kind));
                PropsTitle.Text = layer.Name;
                string kind = Loc.T("Kind." + layer.Kind);
                PropsKind.Text = $"{(kind.StartsWith("Kind.", StringComparison.Ordinal) ? layer.Kind : kind)} · {state.Screen.Name}";
                ShowProperties(Inspector.Design(layer, Turn()));
                ShowCodeOf(layer);
                BehaviorTitle.Text = Loc.T("BehaviorHead");
                break;
            default:
                PropsIcon.Data = Glyph(PanelItems.IconOfScreen(state.Screen.Kind switch
                {
                    ScreenKind.Popup => "popup",
                    ScreenKind.Special => "special",
                    _ => state.Start ? "start" : "page",
                }));
                PropsTitle.Text = state.Screen.Name;
                PropsKind.Text = Loc.Of(state.Screen) + (state.Start ? " · " + Loc.T("StartPageNote") : "");
                ShowProperties(Inspector.ScreenDesign(session, state.Screen, host.PanelModel));
                ShowCode(Inspector.ScreenCode(session, state.Screen), Inspector.Json(state.Screen.Page));
                BehaviorTitle.Text = Loc.T("OpenedByHead");
                break;
        }
        // While the sections are arranged they stand as a list, whatever is selected (EditorWindow.Customize.cs)
        BehaviorBlock.Visibility = Show(state.HasBehavior && !arranging && (!inspector.ShowsProperties || SectionItems.Contains(PanelSections.Behavior)));
        // "Громкость · Press → show Volume" for a link into the screen, "Press → Audio" for the button's own
        BehaviorRows.ItemsSource = state.Behavior.Select(entry => new BehaviorRow(
            (entry.SourceName is { } from ? $"{from} · " : "") + EditorWindow.Describe(entry.Step), entry.Source, entry.LinkKey)).ToList();
        BehaviorNote.Text = state.Hint == BehaviorHint.None ? "" : Loc.T(state.Hint.ToString());
        PropsTitle.Tag = state.CanRename ? state.Group is null ? "name" : InspectorModel.GroupName : null;
        PropertiesBody.Visibility = Show(inspector.ShowsProperties && !arranging);
        SectionsRoom.Visibility = Show(arranging);
        SectionsMore.Visibility = Show(inspector.ShowsProperties);
        CodeBody.Visibility = Show(inspector.ShowsCode);

        static Visibility Show(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;
    }

    private TurnRow Turn() => new([host.Commands["RotateRight"], host.Commands["FlipHorizontal"], host.Commands["FlipVertical"]], host.Run);

    // The panel's head line as shown ("Mute | Button · Home"), null while the card is its head alone (for tests)
    public string? Line => Visibility == Visibility.Visible ? $"{PropsTitle.Text} | {PropsKind.Text}" : null;

    // What the two tabs hold for the selection (for tests)
    public IReadOnlyList<InspectorSection> Sections { get; private set; } = [];
    public IReadOnlyList<InspectorSection> CodeValues { get; private set; } = [];
    public string Code { get; private set; } = "";
    public IReadOnlyList<BehaviorRow> BehaviorLines => BehaviorRows.ItemsSource as IReadOnlyList<BehaviorRow> ?? [];

    // Logic shows the code (Dev Mode), Design the properties
    public bool CodeShown => Visibility == Visibility.Visible && CodeBody.Visibility == Visibility.Visible;

    private static IReadOnlyList<InspectorSection> ShowSections(ObservableCollection<InspectorSectionSlot> slots, IReadOnlyList<InspectorSection> sections)
    {
        var shown = new InspectorSection[sections.Count];
        for (int i = 0; i < sections.Count; i++)
        {
            if (i == slots.Count) slots.Add(new());
            shown[i] = slots[i].Update(sections[i]);
        }
        while (slots.Count > sections.Count) slots.RemoveAt(slots.Count - 1);
        return shown;
    }

    internal IReadOnlyList<string> SectionItems => PanelSections.Shown(settings.SectionOrder, settings.SectionsHidden);
    private IReadOnlyList<InspectorSection> Arranged(IReadOnlyList<InspectorSection> sections) => PanelSections.Arrange(sections, SectionItems, section => section.Key);

    private void ShowProperties(IReadOnlyList<InspectorSection> sections)
    {
        sections = Arranged(sections);
        Sections = inspector.Shown && inspector.ShowsProperties
            ? ShowLayout(PropSections, propertyLayouts, sections, "PropertySection")
            : sections;
        MarkShownState();
    }

    // The state of a button on the canvas (05-079): its name stands out. The panels are not renewed, so
    // the field being typed into keeps its text and caret.
    internal void MarkShownState()
    {
        foreach (var row in Sections.SelectMany(section => section.Rows).OfType<ColorRow>()) row.Shown = row.State == session.ShownState;
    }

    private void StateClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: ColorRow { State: { } role } }) return;
        host.Fields.Finish();  // what is typed is kept first
        session.ShowState(role);
    }

    private static string LayoutKey(IReadOnlyList<InspectorSection> sections) =>
        string.Join("|", sections.Select(section => string.Join(",", section.Rows.Select(row => row switch
        {
            FieldPair field => $"field:{field.Wide}:{field.RightKey is not null}",
            ColorRow color => $"color:{color.Label is not null}:{color.Second is not null}",
            _ => row.GetType().Name,
        }))));

    private static InspectorLayout CreateLayout(StackPanel host, string key, string template)
    {
        var slots = new ObservableCollection<InspectorSectionSlot>();
        var view = new ItemsControl
        {
            ItemsSource = slots,
            ItemTemplate = (DataTemplate)host.FindResource(template),
            Focusable = false,
            Visibility = Visibility.Collapsed,
        };
        host.Children.Add(view);
        return new(key, slots, view);
    }

    private static IReadOnlyList<InspectorSection> ShowLayout(StackPanel host, List<InspectorLayout> layouts, IReadOnlyList<InspectorSection> sections, string template)
    {
        // Different layer kinds need different rows. Keep a few recently used arrangements of controls alive,
        // and bind their fields to the new selection instead of rebuilding the WPF templates on every switch.
        string key = LayoutKey(sections);
        var previous = layouts.FirstOrDefault(item => item.View.Visibility == Visibility.Visible);
        var layout = layouts.FirstOrDefault(item => item.Key == key);
        if (layout is null) layout = CreateLayout(host, key, template);
        else layouts.Remove(layout);
        layouts.Add(layout);
        var shown = ShowSections(layout.Slots, sections);
        if (previous != layout)
        {
            if (previous is not null) previous.View.Visibility = Visibility.Collapsed;
            layout.View.Visibility = Visibility.Visible;
        }
        if (layouts.Count > InspectorCacheLimit)
        {
            host.Children.Remove(layouts[0].View);
            layouts.RemoveAt(0);
        }
        return shown;
    }

    // Realize one arrangement of fields for each control kind when a project opens. The first selection
    // of a common kind then reuses the same WPF templates as later selections.
    internal void Prepare()
    {
        double width = PropSections.ActualWidth;
        if (width <= 0) return;
        foreach (var layer in session.Screen(session.ActiveScreen).Layers.DistinctBy(item => item.Kind))
        {
            PrepareLayout(PropSections, propertyLayouts, Arranged(Inspector.Design(layer, Turn())), "PropertySection", width);
            PrepareLayout(CodeSections, codeLayouts, Inspector.Code(layer), "CodeSection", width);
        }
    }

    private static void PrepareLayout(StackPanel host, List<InspectorLayout> layouts, IReadOnlyList<InspectorSection> sections,
        string template, double width)
    {
        string key = LayoutKey(sections);
        if (layouts.Count >= InspectorCacheLimit || layouts.Any(item => item.Key == key)) return;
        var layout = CreateLayout(host, key, template);
        ShowSections(layout.Slots, sections);
        layout.View.Visibility = Visibility.Hidden;
        layout.View.Measure(new Size(width, double.PositiveInfinity));
        layout.View.Arrange(new Rect(new Point(), layout.View.DesiredSize));
        layout.View.Visibility = Visibility.Collapsed;
        layouts.Add(layout);
    }

    // What a program needs of one layer, and its record
    internal void ShowCodeOf(LayerView layer) => ShowCode(Inspector.Code(layer), Inspector.Json(layer.Data));

    private void ShowCode(IReadOnlyList<InspectorSection> sections, IReadOnlyList<(string Text, CodeKind Kind)> tokens)
    {
        CodeValues = sections;
        Code = Inspector.Text(tokens);
        if (!inspector.Shown || !inspector.ShowsCode) return;
        ShowLayout(CodeSections, codeLayouts, sections, "CodeSection");
        CodeText.Show(Code, tokens);
    }

    private void CopyValueClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ValueRow row) host.CopyText(row.Value);
    }

    private void CopyCodeClick(object sender, RoutedEventArgs e) => host.CopyText(Code);

    private void SwatchClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Swatch { Property: { } field } } swatch) host.OpenColors(swatch, field);
    }

    private void BehaviorClick(object sender, RoutedEventArgs e) => host.OpenBehavior(sender, e);

    private void SectionsMoreClick(object sender, RoutedEventArgs e) => host.ArrangeSections();

    // While layers are dragged. moved: where the selected layers stand in the gesture, null after an edit.
    internal void ShowGeometry(PixelRect rect, IReadOnlyList<PixelRect>? moved)
    {
        PairOf("Position")?.UpdateValues(rect.X.ToString(CultureInfo.InvariantCulture), rect.Y.ToString(CultureInfo.InvariantCulture));
        PairOf("Layout")?.UpdateValues(rect.Width.ToString(CultureInfo.InvariantCulture), rect.Height.ToString(CultureInfo.InvariantCulture));
        if (moved is null)
            foreach (var turn in Sections.SelectMany(section => section.Rows).OfType<TurnRow>()) turn.Refresh();
        if (session.Selected.Count < 2 || PairOf("Spacing") is not { } gaps) return;
        // After an edit the session knows them already; the layers of a gesture stand elsewhere than in the document
        double? Gap(LayerAxis axis) => moved is null ? session.SelectionGap(axis) : session.GapAt(moved, axis);
        gaps.UpdateValues(Inspector.GapText(Gap(LayerAxis.Horizontal)), Inspector.GapText(Gap(LayerAxis.Vertical)));
    }

    // The two fields a section starts with; null when the user took the section off
    private FieldPair? PairOf(string section) => Sections.FirstOrDefault(one => one.Key == section)?.Rows[0] as FieldPair;

    private Geometry Glyph(string key) => (Geometry)FindResource(key);
}
