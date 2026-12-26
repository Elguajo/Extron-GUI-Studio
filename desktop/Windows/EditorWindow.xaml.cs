using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
using Extron.Studio.Core.Panels;
using Extron.Studio.Export;

namespace Extron.Studio.Windows;

// The editor: one canvas for Design and Logic, Try started from either (decision of 18.12.2026). The canvas is
// drawn by CanvasRenderer; everything it shows comes from EditorSession, so the window holds no document state.
// How a row of the left card looks; the panel's model holds what it says. Row tells the template when its highlight changes.
// The layer list keeps its SideRows and gives them the rows of the page shown now (05-019): making the WPF templates of
// the visible rows again took most of a page switch.
public sealed class SideRow(PanelRow row, System.Windows.Media.Geometry icon) : INotifyPropertyChanged
{
    public PanelRow Row { get; private set; } = row;
    public System.Windows.Media.Geometry Icon { get; private set; } = icon;
    public event PropertyChangedEventHandler? PropertyChanged;

    internal void Take(PanelRow row, System.Windows.Media.Geometry icon)
    {
        if (ReferenceEquals(Row, row)) return;
        (Row, Icon) = (row, icon);
        PropertyChanged?.Invoke(this, new(null));  // all of it
    }

    public string? Key => Row.Key;
    public string Name => Row.Name;
    public bool Selected => Row.Selected;
    public Thickness Indent => new(8 + Row.Level * 20, 0, 4, 0);
    public Visibility TwistVisibility => Row.Open is null ? Visibility.Collapsed : Visibility.Visible;
    public double TwistAngle => Row.Open == false ? -90 : 0;
}

public partial class EditorWindow : Window
{
    private EditorSession session = null!;
    private LayerList layerList = null!;
    private ScreenList screenList = null!;
    private InspectorModel inspector = null!;
    private readonly AppSettings settings = AppSettings.Current;
    private Camera camera = new(1, 0, 0);
    private bool fitted = true;          // the view follows the window until the user zooms or pans
    private string? hover;
    private string? hoverLink;  // Logic: the link whose end is under the mouse
    private bool pointsNear;  // a corner of the selection was painted larger, for the mouse beside it
    private Point? panFrom;
    private Point? panTarget;
    private TimeSpan? lastPanFrame;
    private Point? heldFrom, heldAt;  // where the gesture under way began and where the mouse is now
    private TimeSpan? lastEdgeFrame;
    private bool updating;
    private sealed record InspectorLayout(string Key, ObservableCollection<InspectorSectionSlot> Slots, ItemsControl View);
    private const int InspectorCacheLimit = 8;
    private readonly List<InspectorLayout> propertyLayouts = [];
    private readonly List<InspectorLayout> codeLayouts = [];
    // The gesture under way, at most one. BeginTool starts it, EndTool is the only way out.
    private ICanvasTool? tool;
    private MoveResizeTool? drag => tool as MoveResizeTool;
    private bool committingGeometry;
    private const double DragThreshold = MoveResizeTool.Threshold;

    public EditorWindow() : this(Path.Combine(AppContext.BaseDirectory, "Samples", "Home.json")) { }

    public EditorWindow(string? file)
    {
        Theme.Apply(settings.Theme);
        InitializeComponent();
        SetupTools();
        SetupCommands();
        SetupKeys();
        IconStyleOptions.ItemsSource = AppIcons.Options;
        Icon = AppIcons.Find(settings.AppIcon).Image;
        IconStyleOptions.SelectedItem = AppIcons.Find(settings.AppIcon);
        // Export needs no ExporterKit since 05-001: Studio writes the GDL itself; the kit path stays in the
        // export window for comparison until stage 09.
        Loc.Instance.Language = settings.Language;
        PropertyChangedEventHandler languageChanged = (_, _) => { LabelWindow(); ShowKeys(); };
        Loc.Instance.PropertyChanged += languageChanged;
        Theme.Changed += ThemeChanged;
        ScreenFit.Attach(this);
        SetupBars();
        SetupTopBar();
        LabelTools();
        SetupTabs();
        SetupHome();
        SetupDrop();
        SetupControlBar();
        SourceInitialized += (_, _) => TintFrame();
        if (file is null)
        {
            SetSession(EmptySession());
            ShowWelcome();
        }
        else LoadProject(file);
        Closing += ConfirmClose;
        draftTimer.Tick += async (_, _) => await KeepDraft();
        Loaded += (_, _) =>
        {
            if (WelcomeOpen) return;
            OfferRecovery();
            PrepareInspectorLayouts();
        };
        Surface.Paint += Paint;
        Surface.SizeChanged += (_, _) => { if (fitted) Fit(); };
        PreviewKeyDown += KeyPressed;
        PreviewKeyUp += KeyReleased;
        Deactivated += (_, _) => LetHandGo();
        // Another window took the mouse mid-drag: the drag ends where it is, as one step; other gestures are dropped
        Surface.LostMouseCapture += (_, _) => { EndTool(commit: tool?.CommitOnLostCapture == true); EndPan(); Surface.Invalidate(); };
        Closed += (_, _) =>
        {
            StopPanFrames();
            Loc.Instance.PropertyChanged -= languageChanged;
            Theme.Changed -= ThemeChanged;
            session.Changed -= SessionChanged;
            session.StateShown -= StateShown;
            draftTimer.Stop();
            foreach (var open in Projects) { open.File?.Dispose(); open.Spare?.Dispose(); }
            messageTimer.Stop();
            EndTool(commit: false);
        };
    }

    // The language or the keys changed
    private void LabelWindow()
    {
        foreach (var bar in bars) LabelBar(bar);
        foreach (var one in row) one.Rename();
        LabelTopBar();
        LabelTools();
        ControlStrip.Relabel();
        fillingShown = null;
        UpdateControlBar();
        LabelHome();
        if (session is not null) Refresh();
    }

    public EditorSession Session => session;

    // The view: panel pixels to window DIPs (for tests, which set the zoom without a mouse wheel)
    public Camera View
    {
        get => camera;
        set { StopPanFrames(); camera = value; fitted = false; Surface.Invalidate(); }
    }

    private void ThemeChanged()
    {
        TintFrame();
        Surface.Invalidate();
    }

    // Windows draws the frame's line and the system menu in the theme's tone. On systems without this attribute the call fails quietly.
    private void TintFrame()
    {
        int dark = Theme.IsLight ? 0 : 1;
        _ = DwmSetWindowAttribute(new System.Windows.Interop.WindowInteropHelper(this).Handle, 20, ref dark, sizeof(int));  // DWMWA_USE_IMMERSIVE_DARK_MODE
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    // ---------- What the window shows ----------

    private void SessionChanged()
    {
        if (tool is { IsCurrent: false }) EndTool(commit: false);
        TrackDocument();
        // While Try runs, its press/slider/page changes only affect the canvas and status. The editor panels
        // are hidden, and the regular refresh restores them when Try ends.
        if (session.Trying && !ToolBarShown)
        {
            UpdateStatus();
            Surface.Invalidate();
            return;
        }
        Refresh();
    }

    private void Refresh()
    {
        // A move/resize or arrow key only changes the selected layers' geometry.
        if (committingGeometry && session.Layer(session.Selection) is { } moved)
        {
            committingGeometry = false;
            UpdateGeometryInspector(moved.Key, session.SelectionBounds!.Value);
            if (session.Selected.Count == 1) ShowCode(Inspector.Code(moved), Inspector.Json(moved.Data));
            UpdateStatus();
            Surface.Invalidate();
            return;
        }
        updating = true;
        if (openField is { } field && (field.Card != inspector || !inspector.Holds(field.Edit)))
        {
            openField = null;
            Surface.Focus(); // A reused input must not keep the previous selection's editing context.
        }
        DesignMode.IsChecked = session.Mode == EditorMode.Design;
        LogicMode.IsChecked = session.Mode == EditorMode.Logic;
        TryButton.Content = Loc.T(session.Trying ? "Stop" : "Try");
        if (sidesTrying != session.Trying) PlaceSides();

        PanelButton.ToolTip = session.Blank ? Loc.T("NoPanel") : Loc.Format("PanelButtonTip", PanelModel, session.Size.Width, session.Size.Height);
        ShowRows(ScreenRows, screenList.Rows(), ScreenIcon);
        LayersTitle.Text = layerList.Title;
        LayersDot.Visibility = LayersTitle.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowLayerRows();

        ShowInspector();
        ShowPresets();
        DesignMode.IsEnabled = LogicMode.IsEnabled = TryButton.IsEnabled = !session.Blank;
        foreach (var one in ToolCatalog.All) toolButtons[one.Name].IsEnabled = !session.Blank || CanTake(one);
        NewScreenButton.IsEnabled = PanelButton.IsEnabled = session.CanEdit;
        bool logic = session.Mode == EditorMode.Logic;
        UpdateStatus();
        ShowZoom();
        // The bottom bar: hidden in Try; its tools follow the mode, as Figma's in Dev Mode
        ToolBar.Visibility = session.Trying ? Visibility.Collapsed : Visibility.Visible;
        DesignTools.Visibility = logic ? Visibility.Collapsed : Visibility.Visible;
        LogicTools.Visibility = logic ? Visibility.Visible : Visibility.Collapsed;
        if (!choice.Fits(session.Mode)) ChooseTool(ToolChoice.Move);
        ShowArrange();
        ShowTool();
        updating = false;
        if (drag is { Preview: { } current } held) UpdateGeometryInspector(held.Key, current.Rect);
        Surface.Invalidate();
    }

    // The right card: InspectorModel says what it holds, here it gets its icons, words and fields. In Try the card is
    // hidden. With nothing selected it shows the screen and the project, as
    // Figma's right panel shows the page (a departure from PopkaStudio, which shows the head alone).
    private void ShowInspector()
    {
        var state = inspector.Read();
        Props.Visibility = Show(inspector.Shown && !PresetsShown);
        switch (state)
        {
            case { Subject: InspectorSubject.Layers }:
                // How many, the frame around them and, for buttons, their states
                PropsIcon.Data = Glyph("IconGroup");
                PropsTitle.Text = Loc.Format("SelectedLayers", state.Count);
                PropsKind.Text = state.Screen.Name;
                ShowProperties(Inspector.Group(state.Bounds!.Value, session.SelectionGap(LayerAxis.Horizontal), session.SelectionGap(LayerAxis.Vertical), new(session), session.SelectionLocked));
                ShowCode([], []);
                BehaviorTitle.Text = Loc.T("BehaviorHead");
                break;
            case { Layer: { } layer }:
                PropsIcon.Data = KindIcon(layer.Kind);
                PropsTitle.Text = layer.Name;
                string kind = Loc.T("Kind." + layer.Kind);
                PropsKind.Text = $"{(kind.StartsWith("Kind.", StringComparison.Ordinal) ? layer.Kind : kind)} · {state.Screen.Name}";
                ShowProperties(Inspector.Design(layer));
                ShowCode(Inspector.Code(layer), Inspector.Json(layer.Data));
                BehaviorTitle.Text = Loc.T("BehaviorHead");
                break;
            default:
                PropsIcon.Data = ScreenIcon(state.Screen.Kind switch
                {
                    ScreenKind.Popup => "popup",
                    ScreenKind.Offline => "offline",
                    _ => state.Start ? "start" : "page",
                });
                PropsTitle.Text = state.Screen.Name;
                PropsKind.Text = Loc.T("Screen." + state.Screen.Kind) + (state.Start ? " · " + Loc.T("StartPageNote") : "");
                ShowProperties(Inspector.ScreenDesign(session, state.Screen, PanelModel));
                ShowCode(Inspector.ScreenCode(session, state.Screen), Inspector.Json(state.Screen.Page));
                BehaviorTitle.Text = Loc.T("OpenedByHead");
                break;
        }
        // While the sections are arranged they stand as a list, whatever is selected (EditorWindow.Customize.cs)
        bool arranging = ArrangingSections;
        BehaviorBlock.Visibility = Show(state.HasBehavior && !arranging && (!inspector.ShowsProperties || SectionItems.Contains(PanelSections.Behavior)));
        // "Громкость · Press → show Volume" for a link into the screen, "Press → Audio" for the button's own
        BehaviorRows.ItemsSource = state.Behavior.Select(entry => new BehaviorRow(
            (entry.SourceName is { } from ? $"{from} · " : "") + Describe(entry.Step), entry.Source, entry.LinkKey)).ToList();
        BehaviorNote.Text = state.Hint == BehaviorHint.None ? "" : Loc.T(state.Hint.ToString());
        PropsTitle.Tag = state.CanRename ? "name" : null;
        PropertiesBody.Visibility = Show(inspector.ShowsProperties && !arranging);
        SectionsRoom.Visibility = Show(arranging);
        SectionsMore.Visibility = Show(inspector.ShowsProperties);
        ShowFilling(sectionFilling);
        CodeBody.Visibility = Show(inspector.ShowsCode);

        static Visibility Show(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;
    }

    // The model gives the same list while only highlights change; its WPF item containers then stay.
    private static void ShowRows(ItemsControl control, IReadOnlyList<PanelRow> rows, Func<string, System.Windows.Media.Geometry> icon)
    {
        if (ReferenceEquals(control.Tag, rows)) return;
        control.Tag = rows;
        control.ItemsSource = rows.Select(row => new SideRow(row, icon(row.Kind))).ToList();
    }

    private readonly ObservableCollection<SideRow> layerRows = [];

    private void ShowLayerRows()
    {
        var rows = layerList.Rows();
        if (ReferenceEquals(LayerRows.Tag, rows)) return;
        LayerRows.Tag = rows;
        for (int i = 0; i < rows.Count; i++)
        {
            if (i < layerRows.Count) layerRows[i].Take(rows[i], KindIcon(rows[i].Kind));
            else layerRows.Add(new(rows[i], KindIcon(rows[i].Kind)));
        }
        while (layerRows.Count > rows.Count) layerRows.RemoveAt(layerRows.Count - 1);
        LayerRows.ItemsSource ??= layerRows;
        // The mouse did not move, but another layer may stand under it now, or none
        if (LayerRows.IsMouseOver) hover = (Mouse.DirectlyOver as FrameworkElement)?.DataContext is SideRow { Key: { } key } && session.Layer(key) is not null ? key : null;
    }

    // The right card's head line as shown ("Mute | Button · Home"), null while the card is its head alone (for tests)
    public string? InspectorLine => Props.Visibility == Visibility.Visible ? $"{PropsTitle.Text} | {PropsKind.Text}" : null;

    // What the two tabs hold for the selection (for tests)
    public IReadOnlyList<InspectorSection> InspectorSections { get; private set; } = [];
    public IReadOnlyList<InspectorSection> CodeValues { get; private set; } = [];
    public string InspectorCode { get; private set; } = "";
    public IReadOnlyList<BehaviorRow> BehaviorLines => BehaviorRows.ItemsSource as IReadOnlyList<BehaviorRow> ?? [];

    // Logic shows the code (Dev Mode), Design the properties
    public bool CodeShown => Props.Visibility == Visibility.Visible && CodeBody.Visibility == Visibility.Visible;

    private static void ShowSections(ObservableCollection<InspectorSectionSlot> slots, IReadOnlyList<InspectorSection> sections)
    {
        for (int i = 0; i < sections.Count; i++)
        {
            if (i == slots.Count) slots.Add(new());
            slots[i].Update(sections[i]);
        }
        while (slots.Count > sections.Count) slots.RemoveAt(slots.Count - 1);
    }

    private IReadOnlyList<string> SectionItems => PanelSections.Shown(settings.SectionOrder, settings.SectionsHidden);
    private IReadOnlyList<InspectorSection> Arranged(IReadOnlyList<InspectorSection> sections) => PanelSections.Arrange(sections, SectionItems, section => section.Key);

    private void ShowProperties(IReadOnlyList<InspectorSection> sections)
    {
        sections = Arranged(sections);
        InspectorSections = sections;
        MarkShownState();
        if (inspector.Shown && inspector.ShowsProperties)
            ShowLayout(PropSections, propertyLayouts, sections, "PropertySection");
    }

    // The state of a button on the canvas (05-079): its name on the right card stands out. The panels are not renewed, so
    // the field being typed into keeps its text and caret.
    private void MarkShownState()
    {
        foreach (var row in InspectorSections.SelectMany(section => section.Rows).OfType<ColorRow>()) row.Shown = row.State == session.ShownState;
    }

    private void StateShown()
    {
        MarkShownState();
        Surface.Invalidate();
    }

    private void StateClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: ColorRow { State: { } role } }) return;
        if (openField is not null) Surface.Focus();  // what is typed is kept first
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

    private static void ShowLayout(StackPanel host, List<InspectorLayout> layouts, IReadOnlyList<InspectorSection> sections, string template)
    {
        // Different layer kinds need different rows. Keep a few recently used arrangements of controls alive,
        // and bind their fields to the new selection instead of rebuilding the WPF templates on every switch.
        string key = LayoutKey(sections);
        var previous = layouts.FirstOrDefault(item => item.View.Visibility == Visibility.Visible);
        var layout = layouts.FirstOrDefault(item => item.Key == key);
        if (layout is null) layout = CreateLayout(host, key, template);
        else layouts.Remove(layout);
        layouts.Add(layout);
        ShowSections(layout.Slots, sections);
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
    }

    // Realize one arrangement of fields for each control kind when a project opens. The first selection
    // of a common kind then reuses the same WPF templates as later selections.
    private void PrepareInspectorLayouts()
    {
        double width = PropSections.ActualWidth;
        if (width <= 0) return;
        foreach (var layer in session.Screen(session.ActiveScreen).Layers.DistinctBy(item => item.Kind))
        {
            PrepareLayout(PropSections, propertyLayouts, Arranged(Inspector.Design(layer)), "PropertySection", width);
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

    private void ShowCode(IReadOnlyList<InspectorSection> sections, IReadOnlyList<(string Text, CodeKind Kind)> tokens)
    {
        CodeValues = sections;
        InspectorCode = Inspector.Text(tokens);
        if (!inspector.Shown || !inspector.ShowsCode) return;
        ShowLayout(CodeSections, codeLayouts, sections, "CodeSection");
        CodeText.Show(InspectorCode, tokens);
    }

    private void CopyValueClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ValueRow row) Copy(row.Value);
    }

    private void CopyCodeClick(object sender, RoutedEventArgs e) => Copy(InspectorCode);

    private void Copy(string text)
    {
        try { Clipboard.SetText(text); }
        catch (System.Runtime.InteropServices.ExternalException) { Say(Loc.T("CopyFailed")); return; }
        Say(Loc.Format("Copied", text.Contains('\n') ? Loc.T("CodeHead") : text));
    }

    // Public for the tests, which paint into a bitmap
    public void Paint(SkiaSharp.SKCanvas canvas)
    {
        // The corners of the selection grow toward the mouse while it can take them
        var near = ActiveTool == ToolChoice.Move && (tool is null or MoveResizeTool) && panFrom is null ? pointer : null;
        pointsNear = near is { } at && FramePoints.Near(session, camera, at.X, at.Y);
        CanvasRenderer.Draw(canvas, session, camera, tool, settings.HoverOutline ? hover : null, settings.DottedGrid, hoverLink,
            near is { } mouse ? new((float)mouse.X, (float)mouse.Y) : null);
        looseTool?.DrawOver(canvas, camera);
    }

    // ---------- Settings ----------

    private void SettingsClick(object sender, RoutedEventArgs e) => OpenSettings();

    private void OpenSettings()
    {
        updating = true;
        LangEn.IsChecked = Loc.Instance.Language == "en";
        LangRu.IsChecked = Loc.Instance.Language == "ru";
        ThemeDark.IsChecked = !Theme.IsLight;
        ThemeLight.IsChecked = Theme.IsLight;
        GridSwitch.IsChecked = settings.DottedGrid;
        HoverSwitch.IsChecked = settings.HoverOutline;
        ReopenSwitch.IsChecked = settings.ReopenLast;
        updating = false;
        ShowSettings(true);
    }

    public bool SettingsOpen => SettingsLayer.Visibility == Visibility.Visible;

    // PopkaStudio's .start: the field blurs and dims, the window grows from 97 % and fades in
    public void ShowSettings(bool show)
    {
        if (show == SettingsOpen) return;
        ShowLayer(SettingsLayer, SettingsScale, show);
        ShowKeys();
        if (!show) { SettingsButton.Focus(); return; }
        (GeneralTab.IsChecked == true ? GeneralTab : CanvasTab.IsChecked == true ? CanvasTab : KeysTab.IsChecked == true ? KeysTab : AppIconTab).Focus();
    }

    // Settings and About: over the editor, which waits
    private void ShowLayer(Grid layer, System.Windows.Media.ScaleTransform scale, bool show)
    {
        layer.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        EditorArea.Effect = show ? new System.Windows.Media.Effects.BlurEffect { Radius = 12 } : null;
        EditorArea.IsHitTestVisible = TopMenu.IsEnabled = TopTools.IsEnabled = TopTabs.IsEnabled = FindButton.IsEnabled = !show;
        if (!show) return;
        var ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
        var grow = new System.Windows.Media.Animation.DoubleAnimation(0.97, 1, TimeSpan.FromMilliseconds(250)) { EasingFunction = ease };
        scale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, grow);
        scale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, grow);
        layer.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
    }

    private void SettingsCloseClick(object sender, RoutedEventArgs e) => ShowSettings(false);
    private void SettingsBackdropDown(object sender, MouseButtonEventArgs e) => ShowSettings(false);

    private void SettingsTabChecked(object sender, RoutedEventArgs e)
    {
        if (AppIconPane is null) return;  // (while the window is being built)
        GeneralPane.Visibility = sender == GeneralTab ? Visibility.Visible : Visibility.Collapsed;
        CanvasPane.Visibility = sender == CanvasTab ? Visibility.Visible : Visibility.Collapsed;
        KeysPane.Visibility = sender == KeysTab ? Visibility.Visible : Visibility.Collapsed;
        AppIconPane.Visibility = sender == AppIconTab ? Visibility.Visible : Visibility.Collapsed;
        ShowKeys();
    }

    private void IconStyleChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is not ListBox { SelectedItem: AppIcon selected } || settings.AppIcon == selected.Name) return;
        Icon = selected.Image;
        settings.AppIcon = selected.Name;
        settings.Save();
    }

    private void LanguageChecked(object sender, RoutedEventArgs e)
    {
        if (updating) return;
        settings.Language = sender == LangRu ? "ru" : "en";
        settings.Save();
        Loc.Instance.Language = settings.Language;
    }

    private void ThemeChecked(object sender, RoutedEventArgs e)
    {
        if (updating) return;
        settings.Theme = sender == ThemeLight ? "light" : "dark";
        settings.Save();
        Theme.Apply(settings.Theme);
    }

    private void SettingClick(object sender, RoutedEventArgs e)
    {
        settings.DottedGrid = GridSwitch.IsChecked == true;
        settings.HoverOutline = HoverSwitch.IsChecked == true;
        settings.ReopenLast = ReopenSwitch.IsChecked == true;
        settings.Save();
        UpdateStatus();
        Surface.Invalidate();
    }

    // The docked panels cover the field: the fit keeps the screen clear of them. A floating one lies over it, as in Illustrator.
    private Insets Covered() => session.Trying
        ? new Insets(0, 62, 0, 12)
        : canvasOnly ? new Insets(12, 62, 12, 64)
        : new Insets(Docked(DockSide.Left) + ArrangeInset(DockSide.Left) + 24, 62, Docked(DockSide.Right) + ArrangeInset(DockSide.Right) + 24, 64);

    private void Fit()
    {
        if (Surface.ActualWidth <= 0) return;
        StopPanFrames();
        camera = SceneLayout.Fit(session, Surface.ActualWidth, Surface.ActualHeight, Covered());
        fitted = true;
        ShowZoom();
        Surface.Invalidate();
    }

    private void ZoomAt(double factor, Point at)
    {
        StopPanFrames();
        double scale = Math.Clamp(camera.Scale * factor, 0.05, 8);
        double k = scale / camera.Scale;
        camera = new Camera(scale, at.X - (at.X - camera.X) * k, at.Y - (at.Y - camera.Y) * k);
        fitted = false;
        ShowZoom();
        Surface.Invalidate();
    }

    // ---------- Modes and Try ----------

    private (Camera View, bool Fitted)? beforeTry;

    private void SetMode(EditorMode mode)
    {
        if (session.Trying) ToggleTry();
        session.SetMode(mode);
    }

    private void FocusScreen()
    {
        if (session.Trying || session.Blank || Surface.ActualWidth <= 0) return;
        var page = SceneLayout.Place(session).First(p => p.Screen.Key == session.ActiveScreen);
        var inset = Covered();
        double cx = (Surface.ActualWidth + inset.Left - inset.Right) / 2;
        double cy = (Surface.ActualHeight + inset.Top - inset.Bottom) / 2;
        double scale = Math.Min(Math.Max(1, Surface.ActualWidth - inset.Left - inset.Right - 48) / session.Size.Width,
            Math.Max(1, Surface.ActualHeight - inset.Top - inset.Bottom - 96) / session.Size.Height);
        StopPanFrames();
        camera = new Camera(scale, cx - (page.X + session.Size.Width / 2.0) * scale,
            cy - (page.Y + session.Size.Height / 2.0) * scale);
        ShowZoom();
        fitted = false;
        Surface.Invalidate();
    }

    private void ToggleTry()
    {
        if (session.Trying)
        {
            session.StopTry();
            if (beforeTry is { } previous)
            {
                (camera, fitted) = previous;
                beforeTry = null;
                ShowZoom();
                Surface.Invalidate();
            }
            else Fit();
            return;
        }
        try
        {
            beforeTry = (camera, fitted);
            session.StartTry();
            Fit();
        }
        catch (InvalidOperationException ex)
        {
            Dialog.Ask(this, "Try", ex.Message, Loc.T("Ok"));
        }
    }

    // Checked, not Click: the keyboard and screen readers switch the mode too.
    private void ModeChecked(object sender, RoutedEventArgs e)
    {
        if (updating) return;
        var mode = sender == LogicMode ? EditorMode.Logic : EditorMode.Design;
        if (mode != session.Mode || session.Trying) SetMode(mode);
    }
    private void TryClick(object sender, RoutedEventArgs e) => ToggleTry();
    // A button's own row opens Logic; a row of "Opened by" selects the button that opens this screen
    private void BehaviorClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is BehaviorRow { Source: { } source }) { session.Select(source); FocusScreen(); }
        else if (session.Mode == EditorMode.Design) SetMode(EditorMode.Logic);
        else if (sender is FrameworkElement element && element.DataContext is BehaviorRow { LinkKey: { } key } &&
                 session.Document.Behavior is { } graph && graph.Links.FirstOrDefault(l => l.Key == key) is { } link)
        {
            var menu = Menu(element);
            bool Available(ControlEvent trigger, StudioAction action) => graph.FindEquivalentLink(link.Source, trigger, action, link.Target, key) is null;
            Item(menu, "Press", () => session.EditLink(key, ControlEvent.Press), Available(ControlEvent.Press, link.Action));
            Item(menu, "Release", () => session.EditLink(key, ControlEvent.Release), Available(ControlEvent.Release, link.Action));
            foreach (var action in inspector.ActionsFor(key))
                Item(menu, Loc.T(action.ToString()), () => session.EditLink(key, link.Event, action), Available(link.Event, action));
            Item(menu, Loc.T("DeleteAction"), () => session.EditLink(key, null));
            menu.IsOpen = true;
        }
    }

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var modifiers = Keyboard.Modifiers;
        if (Gesture && key is Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt)
        {
            ChangeModifiers(modifiers);
            e.Handled = true;
            return;
        }
        // A panel is being dragged: the keys wait until it is let go
        if (sideDrag is not null) { e.Handled = true; return; }
        if (RowDragging) { e.Handled = EditKey(key, modifiers); return; }
        if (PaletteOpen) { e.Handled = PaletteKey(key, modifiers); return; }
        // Tab and Enter go to its links
        if (AboutOpen) { if (key == Key.Escape) { ShowAbout(false); e.Handled = true; } return; }
        if (!SettingsOpen && !Gesture && CustomizeKey(key, modifiers)) { e.Handled = true; return; }
        // An open menu reads its own keys: the arrows would move the layer
        if (MenuOpen || MainMenuItem.IsKeyboardFocusWithin)
        {
            if (key == Key.F10 && modifiers == ModifierKeys.None) { CloseMenu(); e.Handled = true; }
            return;
        }
        // Settings: its key opens and closes it; while open, Esc closes it and the editor's keys wait (the selection stays)
        if (SettingsOpen)
        {
            // The key that pressed the button is still down: not an answer yet
            if (recording is not null && e.IsRepeat || RecordKey(key, modifiers)) e.Handled = true;
            else if (key == Key.Escape || commands["SettingsCommand"].Has(key, modifiers)) { ShowSettings(false); e.Handled = true; }
            return;
        }
        if (EditKey(key, modifiers)) { e.Handled = true; return; }
        if (key == Key.F10 && modifiers == ModifierKeys.None) { OpenMenu(); e.Handled = true; return; }
        if (WelcomeOpen) { if (key == Key.Escape && canResume) { CloseWelcome(); e.Handled = true; } return; }
        if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase || modifiers != ModifierKeys.None) return;
        if (ToolKey(e.Key, down: true, e.IsRepeat)) { e.Handled = true; return; }
        if (e.Key != Key.Escape) return;
        if (session.Trying) ToggleTry(); else session.Select(null);
        e.Handled = true;
    }

    private void KeyReleased(object sender, KeyEventArgs e)
    {
        ChangeModifiers(Keyboard.Modifiers);
        if ((choice.HandHeld || (!SettingsOpen && !AboutOpen && !WelcomeOpen)) && ToolKey(e.Key, down: false)) e.Handled = true;
    }

    private void Align(LayerAlign align) => CommitGeometry(() => session.AlignSelection(align));

    private void AlignToScreen(LayerAlign align) => CommitGeometry(() => session.AlignSelection(align, toScreen: true));

    // The arrows' steps: 1 px, with Shift 10 px
    private void StepGaps(LayerAxis axis, int sign) =>
        CommitGeometry(() => session.StepSelectionGaps(axis, sign * (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10 : 1)));

    private void Space(LayerAxis axis) => CommitGeometry(() => session.SpaceSelection(axis));

    private void CommitGeometry(Action change)
    {
        committingGeometry = true;
        try { change(); }
        finally { committingGeometry = false; }
    }

    // ---------- The canvas ----------

    private void SurfaceDown(object sender, MouseButtonEventArgs e)
    {
        Surface.Focus();
        var at = e.GetPosition(Surface);
        if (e.ChangedButton == MouseButton.Middle) { StartPan(at); return; }
        if (e.ChangedButton != MouseButton.Left) return;
        if (session.Trying)
        {
            if (SceneLayout.Hit(session, camera, at.X, at.Y) is { } h)
            {
                session.TryPress(h.X, h.Y);
                Surface.CaptureMouse();
            }
            return;
        }
        Press(at, Keyboard.Modifiers, e.ClickCount == 2);
    }

    // The left button went down with the tool the bar shows. Public with DragTo and Release for the tests, which have
    // no mouse: the handlers call the same three.
    public void Press(Point at, ModifierKeys modifiers, bool twice = false)
    {
        var press = CanvasInput.Press(session, camera, ActiveTool, at.X, at.Y, twice, modifiers.HasFlag(ModifierKeys.Shift), modifiers.HasFlag(ModifierKeys.Alt), modifiers.HasFlag(ModifierKeys.Control));
        if (press.Canvas) { PressCanvas(at); return; }
        BeginTool(press.Tool);
        if (press.Tool is not null) heldFrom = at;
        if (press.Pan) StartPan(at);
        clickedFrom = press.Pan && ActiveTool == ToolChoice.Move ? at : null;
        if (press.FocusScreen) FocusScreen();
    }

    private void SurfaceMove(object sender, MouseEventArgs e) => PointAt(e.GetPosition(Surface));

    // Public for the tests, which have no mouse
    public void PointAt(Point at)
    {
        pointer = at;
        if (panFrom is not null) { DragTo(at, Keyboard.Modifiers); return; }
        MoveTo(at);
        ShowPointer();
    }

    private void MoveTo(Point at)
    {
        if (session.Trying)
        {
            if (session.Pressed is not null)
            {
                var (x, y) = camera.ToWorld(at.X, at.Y);  // Try shows its page at the world's origin
                session.TryMove(x, y);
            }
            return;
        }
        if (tool is not null) { DragTo(at, Keyboard.Modifiers); return; }
        if (ActiveTool != ToolChoice.Move) return;
        var under = CanvasInput.Hover(session, camera, at.X, at.Y);
        Surface.Cursor = under.Link is not null ? Cursors.Hand : GripCursor(under.Grip);
        if (under.Layer != hover || under.Link != hoverLink || pointsNear || FramePoints.Near(session, camera, at.X, at.Y))
        {
            (hover, hoverLink) = (under.Layer, under.Link);
            Surface.Invalidate();
        }
    }

    private void SurfaceUp(object sender, MouseButtonEventArgs e)
    {
        if (panFrom is not null)
        {
            DragTo(e.GetPosition(Surface), Keyboard.Modifiers);
            Release();
            return;
        }
        if (tool is not null)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                DragTo(e.GetPosition(Surface), Keyboard.Modifiers);
                Release();
            }
            return;
        }
        if (session.Trying && session.Pressed is not null) session.TryRelease();
        Surface.ReleaseMouseCapture();
    }

    private void SurfaceLeave(object sender, MouseEventArgs e)
    {
        pointer = null;
        ShowPointer();
        if ((hover ?? hoverLink) is null && !pointsNear) return;
        hover = hoverLink = null;
        Surface.Invalidate();
    }

    public PixelRect PlacementRect(string kind, Point from, Point to, bool click) =>
        CreateControlTool.RectFor(session.Size, kind, from.X, from.Y, to.X, to.Y, click);

    // ---------- The gesture under way ----------

    private void BeginTool(ICanvasTool? next)
    {
        if (next is null) return;
        EndTool(commit: false);
        tool = next;
        if (next.ScrollsAtEdge) CompositionTarget.Rendering += EdgeFrame;
        if (next.PulledLink is not null) hoverLink = null;  // the arrow has left the place it was found at
        Surface.CaptureMouse();
        Surface.Invalidate();
    }

    // The only way out of a gesture: a release, Esc, a lost mouse, Try, another mode or document.
    private void EndTool(bool commit, bool released = false)
    {
        if (tool is not { } ended) return;
        tool = null;  // first: what it commits refreshes the window
        if (ended.ScrollsAtEdge) CompositionTarget.Rendering -= EdgeFrame;
        (heldFrom, heldAt, lastEdgeFrame) = (null, null, null);
        try
        {
            Action complete = released ? ended.Release : ended.Commit;
            if (ended is MoveResizeTool move) EndMove(move, commit, complete);
            else if (commit) complete();
        }
        finally
        {
            ended.Dispose();
            Surface.ReleaseMouseCapture();
            Surface.Invalidate();
        }
    }

    // A tool can request returning to Move when the user completes or cancels its gesture.
    private void FinishTool(bool commit)
    {
        bool returnToMove = tool?.ReturnToMoveOnFinish == true;
        var canvas = tool as DrawCanvasTool;
        var (held, loose, at) = (tool, commit ? tool?.LooseEnds ?? [] : [], heldAt);
        EndTool(commit, released: commit);
        if (loose.Count > 0 && at is { } end) AskTarget(held!, loose, end);
        if (canvas is not null && commit) CanvasDrawn(canvas.Made);
        if (returnToMove) ChooseTool(ToolChoice.Move);
    }

    // A drag of a known layer without looking under the mouse, for the tests
    public void StartDrag(string key, Grip grip, Point at)
    {
        if (!session.CanEdit) return;
        EndTool(commit: false);
        BeginTool(new MoveResizeTool(session, key, grip, at.X, at.Y));
    }

    public void DragTo(Point at, ModifierKeys modifiers)
    {
        if (panFrom is { } from)
        {
            if (at == from) return;
            if (clickedFrom is { } first && (at - first).Length > ClickReach) clickedFrom = null;
            if (panTarget is null) CompositionTarget.Rendering += PanFrame;
            panTarget = (panTarget ?? new Point(camera.X, camera.Y)) + (at - from);
            panFrom = at;
            fitted = false;
            return;
        }
        if (tool is not null) heldAt = at;
        ShowGesture(tool?.Update(camera, at.X, at.Y, modifiers.HasFlag(ModifierKeys.Shift), modifiers.HasFlag(ModifierKeys.Alt)));
    }

    private void EdgeFrame(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (lastEdgeFrame == now) return;
        // A frame that came late does not throw the field forward
        double elapsed = lastEdgeFrame is { } last ? Math.Min(50, (now - last).TotalMilliseconds) : 0;
        lastEdgeFrame = now;
        ScrollAtEdge(elapsed);
    }

    // An arrow held at the edge of the field scrolls it. Public for the tests, which wait for no frames.
    public void ScrollAtEdge(double milliseconds)
    {
        if (tool is not { ScrollsAtEdge: true } || heldFrom is not { } from || heldAt is not { } at) return;
        var moved = EdgeScroll.Step(session, camera, Surface.ActualWidth, Surface.ActualHeight, Covered(), (from.X, from.Y), (at.X, at.Y), milliseconds);
        if (moved == camera) return;
        fitted = false;
        MoveCamera(new(moved.X, moved.Y));
        DragTo(at, Keyboard.Modifiers);
    }

    // Shift or Alt during a gesture, the mouse standing still. Public for the tests, which have no keyboard.
    public void ChangeModifiers(ModifierKeys modifiers) =>
        ShowGesture(tool?.ModifiersChanged(camera, modifiers.HasFlag(ModifierKeys.Shift), modifiers.HasFlag(ModifierKeys.Alt)));

    private void ShowGesture(bool? changed)
    {
        if (changed != true) return;
        if (drag is { Preview: { } preview } move) UpdateGeometryInspector(move.Key, preview.Rect);
        Surface.Invalidate();
    }

    private void UpdateGeometryInspector(string key, PixelRect rect)
    {
        ControlStrip.ShowGeometry(rect, SelectedRects);
        if (session.Selection != key) return;
        PairOf("Position")?.UpdateValues(rect.X.ToString(CultureInfo.InvariantCulture), rect.Y.ToString(CultureInfo.InvariantCulture));
        PairOf("Layout")?.UpdateValues(rect.Width.ToString(CultureInfo.InvariantCulture), rect.Height.ToString(CultureInfo.InvariantCulture));
        if (session.Selected.Count < 2 || PairOf("Spacing") is not { } gaps) return;
        // After an edit the session knows them already; the layers of a gesture stand elsewhere than in the document
        var rects = drag?.Preview is null ? null : SelectedRects();
        int? Gap(LayerAxis axis) => rects is null ? session.SelectionGap(axis) : LayerGeometry.Gap(rects, axis);
        gaps.UpdateValues(Inspector.GapText(Gap(LayerAxis.Horizontal)), Inspector.GapText(Gap(LayerAxis.Vertical)));
    }

    // Where the selected layers stand now, in a gesture too
    private IReadOnlyList<PixelRect> SelectedRects() => [.. drag?.Preview?.Rects().Values ?? session.SelectedLayers.Select(layer => layer.Rect)];

    // The two fields a section starts with; null when the user took the section off
    private FieldPair? PairOf(string section) => InspectorSections.FirstOrDefault(one => one.Key == section)?.Rows[0] as FieldPair;

    public void EndDrag() => EndTool(commit: true);

    public void Release()
    {
        if (panFrom is null) FinishTool(commit: true);
        else
        {
            EndPan();
            Surface.ReleaseMouseCapture();
            // A click between the screens in Logic: nothing is chosen (05-084)
            if (clickedFrom is not null && session.CanLink) session.Select(null);
            clickedFrom = null;
        }
    }

    private void EndMove(MoveResizeTool move, bool commit, Action complete)
    {
        if (!commit || move.Preview is { InGap: true })
            UpdateGeometryInspector(move.Key, move.Start);
        else if (move.Preview is null)
        {
            if (move.Blocked) SayLocked();
            complete();  // A click can change the selection and needs a full refresh.
        }
        else if (move.ChangesPage || move.Copies)  // new rows in the list too
        {
            try { complete(); }
            catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException)
            {
                UpdateGeometryInspector(move.Key, move.Start);
                Warn(ex.Message);
            }
        }
        else CommitGeometry(complete);
    }

    public SnapGuides Guides => drag?.Preview?.Guides ?? default;
    public bool Gesture => tool is not null;
    public bool Dragging => drag is not null;
    public bool Marqueeing => tool is MarqueeTool;

    private static Cursor? GripCursor(Grip grip) => grip switch
    {
        Grip.Left | Grip.Top or Grip.Right | Grip.Bottom => Cursors.SizeNWSE,
        Grip.Right | Grip.Top or Grip.Left | Grip.Bottom => Cursors.SizeNESW,
        Grip.Left or Grip.Right => Cursors.SizeWE,
        Grip.Top or Grip.Bottom => Cursors.SizeNS,
        _ => null
    };

    private void SurfaceWheel(object sender, MouseWheelEventArgs e) => ZoomAt(Math.Exp(e.Delta / 120.0 * 0.15), e.GetPosition(Surface));

    private void StartPan(Point at)
    {
        EndPan();
        panFrom = at;
        Surface.CaptureMouse();
    }

    private void PanFrame(object? sender, EventArgs e)
    {
        if (panTarget is not { } target) return;
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (lastPanFrame == now) return;
        // Exponential follow in screen units. Bound the lag on fast strokes at every zoom.
        double elapsed = lastPanFrame is { } last ? (now - last).TotalMilliseconds : 12;
        lastPanFrame = now;
        var gap = target - new Point(camera.X, camera.Y);
        double remaining = Math.Min(12, gap.Length * Math.Exp(-elapsed / 12));
        if (remaining < .05)
        {
            StopPanFrames();
            MoveCamera(target);
        }
        else MoveCamera(target - gap * (remaining / gap.Length));
    }

    private void MoveCamera(Point position)
    {
        camera = camera with { X = position.X, Y = position.Y };
        ShowPointer();
        Surface.Invalidate();
    }

    private void StopPanFrames()
    {
        if (panTarget is null) return;
        CompositionTarget.Rendering -= PanFrame;
        panTarget = null;
        lastPanFrame = null;
    }

    private void EndPan()
    {
        panFrom = null;
        if (panTarget is not { } target) return;
        StopPanFrames();
        MoveCamera(target);
    }

    private void ZoomIn(object sender, RoutedEventArgs e) => ZoomAt(1.25, Middle);
    private void ZoomOut(object sender, RoutedEventArgs e) => ZoomAt(0.8, Middle);
    private void FitClick(object sender, RoutedEventArgs e) => Fit();

    // "Press → Audio", "Press → show Volume", "Release → hide Volume"
    public static string Describe(BehaviorStep step) => $"{step.Event} → " + step.Action switch
    {
        StudioAction.Navigate => step.Target,
        StudioAction.ShowPopup => Loc.Format("Show", step.Target),
        _ => Loc.Format("Hide", step.Target)
    };

    // ---------- The left card ----------

    private System.Windows.Media.Geometry ScreenIcon(string kind) => Glyph(kind switch
    {
        "start" => "IconHome",
        "popups" => "IconGroup",
        "popup" => "IconPopup",
        "offline" => "IconOffline",
        _ => "IconPage"
    });

    private System.Windows.Media.Geometry Glyph(string key) => (System.Windows.Media.Geometry)FindResource(key);

    private System.Windows.Media.Geometry KindIcon(string kind) =>
        Glyph("Icon" + (ControlCatalog.Find(kind)?.Title ?? "Unknown"));

    private void ScreenRowClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not SideRow row) return;
        if (row.Key is null)
        {
            screenList.TogglePopups();
            Refresh();
            return;
        }
        session.ShowScreen(row.Key);
        FocusScreen();
    }

    private void LayerRowClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is SideRow { Key: { } key }) PickLayer(key, Keyboard.Modifiers);
    }

    // A row under the mouse frames its layer on the canvas, as in Figma (05-066)
    private void LayerRowEnter(object sender, MouseEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not SideRow { Key: { } key }) return;
        (hover, hoverLink) = (key, null);
        Surface.Invalidate();
    }

    private void LayerRowLeave(object sender, MouseEventArgs e)
    {
        if (hover is null) return;
        hover = null;
        Surface.Invalidate();
    }

    public void PickLayer(string key, ModifierKeys modifiers) =>
        layerList.Pick(key, modifiers.HasFlag(ModifierKeys.Shift), modifiers.HasFlag(ModifierKeys.Control));

    // ---------- Files ----------

    // The session's document, not the file: once the editor gets edit commands, their result is what is exported.
    private void Export() =>
        Dialog.ShowOver(this, new ExportWindow(session.Document, tab?.File is null ? tab?.Name + ".studio.json" : path) { Owner = this, Icon = Icon });
}
