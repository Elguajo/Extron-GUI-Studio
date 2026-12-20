using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
using Extron.Studio.Export;

namespace Extron.Studio.Windows;

// The editor: one canvas for Design and Logic, Try started from either (decision of 18.12.2026). The canvas is
// drawn by CanvasRenderer; everything it shows comes from EditorSession, so the window holds no document state.
// A row of the left card: a screen, the popup group (Key null) or a layer.
public sealed record SideRow(string? Key, string Name, System.Windows.Media.Geometry Icon, int Level, bool Selected) : INotifyPropertyChanged
{
    private bool selected = Selected;
    public bool Selected
    {
        get => selected;
        set
        {
            if (selected == value) return;
            selected = value;
            PropertyChanged?.Invoke(this, new(nameof(Selected)));
        }
    }
    public event PropertyChangedEventHandler? PropertyChanged;

    public double Twist { get; init; } = double.NaN;
    public Thickness Indent => new(8 + Level * 20, 0, 4, 0);
    public Visibility TwistVisibility => double.IsNaN(Twist) ? Visibility.Collapsed : Visibility.Visible;
    public double TwistAngle => double.IsNaN(Twist) ? 0 : Twist;
}

public partial class EditorWindow : Window
{
    private EditorSession session = null!;
    private readonly AppSettings settings = AppSettings.Current;
    private string path = "";
    private Camera camera = new(1, 0, 0);
    private bool fitted = true;          // the view follows the window until the user zooms or pans
    private string? hover;
    private Point? panFrom;
    // The bottom bar's tool (04-006): Hand chosen, or Space held for a moment, as in Figma
    private bool handTool, spaceHand;
    private string? createKind;
    private bool linkTool;
    private (string Kind, string Screen, Point From, Point ViewFrom)? placement;
    private string? linkSource;
    private Point? gesturePointer;
    private bool Hand => (handTool || spaceHand) && !session.Trying;
    private bool updating;
    private sealed record InspectorLayout(string Key, ObservableCollection<InspectorSectionSlot> Slots, ItemsControl View);
    private const int InspectorCacheLimit = 8;
    private readonly List<InspectorLayout> propertyLayouts = [];
    private readonly List<InspectorLayout> codeLayouts = [];
    private MoveResizeTool? drag;
    private SelectionAction pressed;     // what a release without a movement does to the selection
    private MarqueeTool? marquee;
    private bool committingGeometry;
    private const double DragThreshold = MoveResizeTool.Threshold;

    public EditorWindow() : this(Path.Combine(AppContext.BaseDirectory, "Samples", "Home.json")) { }

    public EditorWindow(string? file)
    {
        InitializeComponent();
        IconStyleOptions.ItemsSource = AppIcons.Options;
        Icon = AppIcons.Find(settings.AppIcon).Image;
        IconStyleOptions.SelectedItem = AppIcons.Find(settings.AppIcon);
        // Export needs no ExporterKit since 05-001: Studio writes the GDL itself; the kit path stays in the
        // export window for comparison until stage 09.
        Loc.Instance.Language = settings.Language;
        PropertyChangedEventHandler languageChanged = (_, _) =>
        {
            foreach (var bar in bars) LabelBar(bar);
            if (session is not null) Refresh();
        };
        Loc.Instance.PropertyChanged += languageChanged;
        FitToScreen();
        SetupBars();
        SourceInitialized += (_, _) => DarkCaption();
        if (file is null)
        {
            SetSession(new EditorSession(StudioDocument.Create("tlp-pro-1025m", "Studio")));
            ShowWelcome();
        }
        else LoadProject(file);
        Closing += ConfirmClose;
        draftTimer.Tick += (_, _) => FlushDraft();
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
        Deactivated += (_, _) => { if (spaceHand) { spaceHand = false; ShowTool(); } };
        // Another window took the mouse mid-drag: the drag ends where it is, as one step
        Surface.LostMouseCapture += (_, _) => { if (drag is not null) EndDrag(); marquee = null; placement = null; linkSource = null; gesturePointer = null; panFrom = null; Surface.Invalidate(); };
        Closed += (_, _) =>
        {
            Loc.Instance.PropertyChanged -= languageChanged;
            session.Changed -= SessionChanged;
            draftTimer.Stop();
            project?.Dispose();
            copiedTimer?.Stop();
            CancelDrag();
        };
    }

    public EditorSession Session => session;

    // The view: panel pixels to window DIPs (for tests, which set the zoom without a mouse wheel)
    public Camera View
    {
        get => camera;
        set { camera = value; fitted = false; Surface.Invalidate(); }
    }

    // 1440 × 900 does not fit a laptop's work area at 125–150 %: the title bar with its buttons went above the
    // screen. The window takes at most the work area less a margin, centered in it.
    private void FitToScreen()
    {
        var area = SystemParameters.WorkArea;
        Width = Math.Min(Width, area.Width - 48);
        Height = Math.Min(Height, area.Height - 48);
        MinWidth = Math.Min(MinWidth, Width);
        MinHeight = Math.Min(MinHeight, Height);
    }

    // The title bar in the field's colour (#131416) with light text, as PopkaStudio's window has no bright bar.
    // Windows 11 DWM attributes; on older systems the calls fail quietly and the bar stays as it is.
    private void DarkCaption()
    {
        var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        int on = 1, caption = 0x00161413, text = 0x00EEECEC;  // COLORREF is 0x00BBGGRR
        _ = DwmSetWindowAttribute(handle, 20, ref on, sizeof(int));        // DWMWA_USE_IMMERSIVE_DARK_MODE
        _ = DwmSetWindowAttribute(handle, 35, ref caption, sizeof(int));   // DWMWA_CAPTION_COLOR
        _ = DwmSetWindowAttribute(handle, 36, ref text, sizeof(int));      // DWMWA_TEXT_COLOR
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    // ---------- What the window shows ----------

    private void SessionChanged()
    {
        if (drag is { IsCurrent: false }) CancelDrag();
        if (marquee is { IsCurrent: false }) EndMarquee(commit: false);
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
            Surface.Invalidate();
            return;
        }
        updating = true;
        if (fieldEdit is { } edit && (edit.Session != session || edit.Key != (session.Selection ?? session.ActiveScreen)))
        {
            fieldEdit = null;
            Surface.Focus(); // A reused input must not keep the previous selection's editing context.
        }
        DesignMode.IsChecked = session.Mode == EditorMode.Design;
        LogicMode.IsChecked = session.Mode == EditorMode.Logic;
        TryButton.Content = Loc.T(session.Trying ? "Stop" : "Try");
        ShowLeftBody(!session.Trying);

        ProjectName.Text = session.Document.Name;
        AddCount.Text = "4";
        PanelTile.Content = session.Document.Profile switch
        {
            "tlp-pro-1025m" => "1025M",
            "tlp-pro-300m-portrait" => "300M",
            var other => other ?? ""
        };
        PanelTile.ToolTip = Loc.Format("PanelTip", session.Size.Width, session.Size.Height);
        PanelName.Text = "TLP Pro " + PanelTile.Content;
        PanelButton.ToolTip = Loc.Format("PanelButtonTip", PanelName.Text, session.Size.Width, session.Size.Height);
        UpdateSideRows(ScreenRows, ScreenTree());
        LayersTitle.Text = session.Screen(session.ActiveScreen).Name;
        // The front layer on top, as PopkaStudio's list
        UpdateSideRows(LayerRows, session.Screen(session.ActiveScreen).Layers.Reverse()
            .Select(l => new SideRow(l.Key, l.Name, KindIcon(l.Kind), 0, session.IsSelected(l.Key))).ToList());

        var layer = session.Layer(session.Selection);
        var screen = session.Screen(session.ActiveScreen);
        // In Try the card is its head alone, as PopkaStudio's .right.bare. With nothing selected it shows the screen
        // and the project, as Figma's right panel shows the page (a departure from PopkaStudio, which shows the head alone)
        Props.Visibility = session.Trying ? Visibility.Collapsed : Visibility.Visible;
        List<BehaviorRow> behavior;
        bool several = session.Selected.Count > 1;
        if (several)
        {
            // Several layers: how many and the frame around them. Their shared properties come with "mixed" values later.
            PropsIcon.Data = Glyph("IconGroup");
            PropsTitle.Text = Loc.Format("SelectedLayers", session.Selected.Count);
            PropsKind.Text = screen.Name;
            ShowProperties(Inspector.Group(session.SelectionBounds!.Value));
            ShowCode([], []);
            behavior = [];
            BehaviorBlock.Visibility = Visibility.Collapsed;
        }
        else if (layer is not null)
        {
            PropsIcon.Data = KindIcon(layer.Kind);
            PropsTitle.Text = layer.Name;
            string kind = Loc.T("Kind." + layer.Kind);
            PropsKind.Text = $"{(kind.StartsWith("Kind.", StringComparison.Ordinal) ? layer.Kind : kind)} · {screen.Name}";
            ShowProperties(Inspector.Design(layer));
            ShowCode(Inspector.Code(layer), Inspector.Json(layer.Data));
            behavior = layer.Kind == "button" ? session.BehaviorOf(layer.Key).Zip(
                session.Document.Behavior?.Links.Where(l => l.Source == layer.Key) ?? [], (s, l) => new BehaviorRow(Describe(s), LinkKey: l.Key)).ToList() : [];
            BehaviorBlock.Visibility = layer.Kind == "button" ? Visibility.Visible : Visibility.Collapsed;
            BehaviorTitle.Text = Loc.T("BehaviorHead");
            BehaviorNote.Text = behavior.Count == 0
                ? Loc.T("NoActions")
                : session.Mode == EditorMode.Design ? Loc.T("OpensLogic") : "";
        }
        else
        {
            bool start = screen.Key == (session.StartPage ?? session.Screens[0].Key);
            PropsIcon.Data = Glyph(screen.Kind switch
            {
                ScreenKind.Popup => "IconPopup",
                ScreenKind.Offline => "IconOffline",
                _ => start ? "IconHome" : "IconPage",
            });
            PropsTitle.Text = screen.Name;
            PropsKind.Text = Loc.T("Screen." + screen.Kind) + (start ? " · " + Loc.T("StartPageNote") : "");
            ShowProperties(Inspector.ScreenDesign(session, screen, PanelName.Text));
            ShowCode(Inspector.ScreenCode(session, screen), Inspector.Json(screen.Page));
            // The links that lead here ("Громкость · Press → show Volume"): a row selects that button
            behavior = session.LinksTo(screen.Key).Select(link => new BehaviorRow(
                $"{session.Layer(link.Source)?.Name ?? link.Source} · {Describe(new BehaviorStep(link.Event, link.Action, screen.Name))}", link.Source)).ToList();
            BehaviorBlock.Visibility = Visibility.Visible;
            BehaviorTitle.Text = Loc.T("OpenedByHead");
            BehaviorNote.Text = behavior.Count > 0 ? Loc.T("SelectsSource") : start ? Loc.T("StartOpensFirst") : Loc.T("NothingOpens");
        }
        PropsTitle.Tag = session.CanEdit && !several && (layer is not null || screen.Kind != ScreenKind.Offline) ? "name" : null;
        ScreensTile.IsEnabled = ControlsTile.IsEnabled = NewScreenButton.IsEnabled = session.CanEdit;
        PanelButton.IsEnabled = PanelTile.IsEnabled = session.CanEdit;
        BehaviorRows.ItemsSource = behavior;
        bool logic = session.Mode == EditorMode.Logic;
        PropertiesBody.Visibility = logic ? Visibility.Collapsed : Visibility.Visible;
        CodeBody.Visibility = logic && !several ? Visibility.Visible : Visibility.Collapsed;

        UpdateStatus();
        ZoomValue.Content = $"{Math.Round(camera.Scale * 100)}%";
        // The bottom bar: hidden in Try (Status takes its place); its tools follow the mode, as Figma's in Dev Mode
        ToolBar.Visibility = session.Trying ? Visibility.Collapsed : Visibility.Visible;
        DesignTools.Visibility = logic ? Visibility.Collapsed : Visibility.Visible;
        LogicTools.Visibility = logic ? Visibility.Visible : Visibility.Collapsed;
        if ((logic && createKind is not null) || (!logic && linkTool)) MoveTool.IsChecked = true;
        StatusCard.Margin = new Thickness(0, 0, 0, session.Trying ? 12 : 64);
        ShowTool();
        updating = false;
        if (drag is { Preview: { } current } held) UpdateGeometryInspector(held.Key, current.Rect);
        Surface.Invalidate();
    }

    private void UpdateStatus()
    {
        Status.Text = session.Trying
            ? Loc.Format("TryStatus", session.Screen(session.TryPage!).Name + (session.TryPopup is { } p ? $" + {session.Screen(p).Name}" : ""))
            : $"{Path.GetFileName(path)} · {session.Size.Width} × {session.Size.Height}";
    }

    // A geometry edit or a selection leaves the tree structure the same. Keep its WPF item containers,
    // and change only the selection highlights; add, delete, rename and reorder still rebuild the list.
    private static void UpdateSideRows(ItemsControl control, IReadOnlyList<SideRow> rows)
    {
        if (control.ItemsSource is IReadOnlyList<SideRow> previous && previous.Count == rows.Count &&
            previous.Zip(rows).All(pair => pair.First.Key == pair.Second.Key && pair.First.Name == pair.Second.Name &&
                pair.First.Icon == pair.Second.Icon && pair.First.Level == pair.Second.Level && pair.First.Twist.Equals(pair.Second.Twist)))
        {
            for (int i = 0; i < rows.Count; i++) previous[i].Selected = rows[i].Selected;
            return;
        }
        control.ItemsSource = rows;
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

    private void ShowProperties(IReadOnlyList<InspectorSection> sections)
    {
        InspectorSections = sections;
        if (!session.Trying && session.Mode == EditorMode.Design)
            ShowLayout(PropSections, propertyLayouts, sections, "PropertySection");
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
            PrepareLayout(PropSections, propertyLayouts, Inspector.Design(layer), "PropertySection", width);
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
        if (session.Trying || session.Mode != EditorMode.Logic) return;
        ShowLayout(CodeSections, codeLayouts, sections, "CodeSection");
        CodeText.Show(InspectorCode, tokens);
    }

    private void CopyValueClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ValueRow row) Copy(row.Value);
    }

    private void CopyCodeClick(object sender, RoutedEventArgs e) => Copy(InspectorCode);

    // The bottom card says what was copied for a moment, as Figma's "Copied to clipboard"
    private System.Windows.Threading.DispatcherTimer? copiedTimer;

    private void Copy(string text)
    {
        try { Clipboard.SetText(text); }
        catch (System.Runtime.InteropServices.ExternalException) { Status.Text = Loc.T("CopyFailed"); return; }
        string first = text.Split('\n')[0];
        Status.Text = Loc.Format("Copied", text.Contains('\n') ? Loc.T("CodeHead") : first);
        copiedTimer ??= new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.6) };
        copiedTimer.Tick -= CopiedOver;
        copiedTimer.Tick += CopiedOver;
        copiedTimer.Stop();
        copiedTimer.Start();
    }

    private void CopiedOver(object? sender, EventArgs e)
    {
        copiedTimer!.Stop();
        Refresh();
    }

    private void Paint(SkiaSharp.SKCanvas canvas)
    {
        CanvasRenderer.Draw(canvas, session, camera, settings.HoverOutline ? hover : null, settings.DottedGrid, drag?.Preview, marquee);
        if (gesturePointer is not { } at) return;
        using var pen = new SkiaSharp.SKPaint { Color = Palette.Accent, IsAntialias = true, Style = SkiaSharp.SKPaintStyle.Stroke, StrokeWidth = 1.5f };
        if (placement is { } add)
        {
            var (x, y) = camera.ToWorld(at.X, at.Y);
            var page = SceneLayout.Place(session).First(p => p.Screen.Key == add.Screen);
            var rect = PlacementRect(add.Kind, add.From, new Point(x - page.X, y - page.Y), (at - add.ViewFrom).Length < DragThreshold);
            var first = camera.ToView(page.X + rect.X, page.Y + rect.Y);
            var last = camera.ToView(page.X + rect.Right, page.Y + rect.Bottom);
            canvas.DrawRect(new SkiaSharp.SKRect(first.X, first.Y, last.X, last.Y), pen);
        }
        else if (linkSource is { } source && session.Layer(source) is { } layer &&
            SceneLayout.Place(session).FirstOrDefault(p => p.Screen.Key == session.OwnerOf(source)?.Key) is { } owner)
        {
            var start = camera.ToView(owner.X + layer.X + layer.Width / 2.0, owner.Y + layer.Y + layer.Height / 2.0);
            canvas.DrawLine(start.X, start.Y, (float)at.X, (float)at.Y, pen);
        }
    }

    // ---------- Settings ----------

    private void SettingsClick(object sender, RoutedEventArgs e)
    {
        updating = true;
        LangEn.IsChecked = Loc.Instance.Language == "en";
        LangRu.IsChecked = Loc.Instance.Language == "ru";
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
        SettingsLayer.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        Workspace.Effect = show ? new System.Windows.Media.Effects.BlurEffect { Radius = 12 } : null;
        Workspace.IsHitTestVisible = !show;
        if (!show) { (WelcomeOpen ? WelcomeSettings : SettingsButton).Focus(); return; }
        var ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
        var grow = new System.Windows.Media.Animation.DoubleAnimation(0.97, 1, TimeSpan.FromMilliseconds(250)) { EasingFunction = ease };
        SettingsScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, grow);
        SettingsScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, grow);
        SettingsLayer.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
        (GeneralTab.IsChecked == true ? GeneralTab : CanvasTab.IsChecked == true ? CanvasTab : AppIconTab).Focus();
    }

    private void SettingsCloseClick(object sender, RoutedEventArgs e) => ShowSettings(false);
    private void SettingsBackdropDown(object sender, MouseButtonEventArgs e) => ShowSettings(false);

    private void SettingsTabChecked(object sender, RoutedEventArgs e)
    {
        if (AppIconPane is null) return;  // (while the window is being built)
        GeneralPane.Visibility = sender == GeneralTab ? Visibility.Visible : Visibility.Collapsed;
        CanvasPane.Visibility = sender == CanvasTab ? Visibility.Visible : Visibility.Collapsed;
        AppIconPane.Visibility = sender == AppIconTab ? Visibility.Visible : Visibility.Collapsed;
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

    private void SettingClick(object sender, RoutedEventArgs e)
    {
        settings.DottedGrid = GridSwitch.IsChecked == true;
        settings.HoverOutline = HoverSwitch.IsChecked == true;
        settings.ReopenLast = ReopenSwitch.IsChecked == true;
        settings.Save();
        Surface.Invalidate();
    }

    // The floating panels cover the field: the fit keeps the screen clear of them.
    private Insets Covered() => session.Trying
        ? new Insets(0, 62, 0, 52)
        : new Insets(Folded(LeftPanel) ? 60 : 280, 62, Folded(RightPanel) ? 60 : 300, 104);

    private void Fit()
    {
        if (Surface.ActualWidth <= 0) return;
        camera = SceneLayout.Fit(session, Surface.ActualWidth, Surface.ActualHeight, Covered());
        fitted = true;
        ZoomValue.Content = $"{Math.Round(camera.Scale * 100)}%";
        Surface.Invalidate();
    }

    private void ZoomAt(double factor, Point at)
    {
        double scale = Math.Clamp(camera.Scale * factor, 0.05, 8);
        double k = scale / camera.Scale;
        camera = new Camera(scale, at.X - (at.X - camera.X) * k, at.Y - (at.Y - camera.Y) * k);
        fitted = false;
        ZoomValue.Content = $"{Math.Round(camera.Scale * 100)}%";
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
        if (session.Trying || Surface.ActualWidth <= 0) return;
        var page = SceneLayout.Place(session).First(p => p.Screen.Key == session.ActiveScreen);
        var inset = Covered();
        double cx = (Surface.ActualWidth + inset.Left - inset.Right) / 2;
        double cy = (Surface.ActualHeight + inset.Top - inset.Bottom) / 2;
        double scale = Math.Min(Math.Max(1, Surface.ActualWidth - inset.Left - inset.Right - 48) / session.Size.Width,
            Math.Max(1, Surface.ActualHeight - inset.Top - inset.Bottom - 96) / session.Size.Height);
        camera = new Camera(scale, cx - (page.X + session.Size.Width / 2.0) * scale,
            cy - (page.Y + session.Size.Height / 2.0) * scale);
        ZoomValue.Content = $"{Math.Round(scale * 100)}%";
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
                ZoomValue.Content = $"{Math.Round(camera.Scale * 100)}%";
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
            MessageBox.Show(this, ex.Message, "Try", MessageBoxButton.OK, MessageBoxImage.Warning);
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
                 session.Document.Behavior?.Links.FirstOrDefault(l => l.Key == key) is { } link)
        {
            var menu = Menu(element);
            Item(menu, "Press", () => session.EditLink(key, ControlEvent.Press));
            Item(menu, "Release", () => session.EditLink(key, ControlEvent.Release));
            if (link.Action != StudioAction.Navigate)
            {
                Item(menu, Loc.T("ShowPopup"), () => session.EditLink(key, link.Event, StudioAction.ShowPopup));
                Item(menu, Loc.T("HidePopup"), () => session.EditLink(key, link.Event, StudioAction.HidePopup));
            }
            Item(menu, Loc.T("DeleteAction"), () => session.EditLink(key, null));
            menu.IsOpen = true;
        }
    }

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        if (drag is { } current && (e.Key == Key.System ? e.SystemKey : e.Key) is Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt)
        {
            DragTo(new Point(current.LastX, current.LastY), Keyboard.Modifiers);
            e.Handled = true;
            return;
        }
        if (!WelcomeOpen && !SettingsOpen && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Alt) &&
            (e.Key == Key.System ? e.SystemKey : e.Key) == Key.D0)
        {
            ResetBars();
            e.Handled = true;
            return;
        }
        // Settings: Ctrl+, opens and closes it; while open, Esc closes it and the editor's keys wait (the selection stays)
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.OemComma) { if (SettingsOpen) ShowSettings(false); else SettingsClick(this, e); e.Handled = true; return; }
        if (SettingsOpen) { if (e.Key == Key.Escape) { ShowSettings(false); e.Handled = true; } return; }
        if (FileKey(e.Key, Keyboard.Modifiers)) { e.Handled = true; return; }
        if (WelcomeOpen) return;
        if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase) return;
        if (EditKey(e.Key, Keyboard.Modifiers)) { e.Handled = true; return; }
        if (Keyboard.Modifiers != ModifierKeys.None) return;
        if (ToolKey(e.Key, down: true, e.IsRepeat)) { e.Handled = true; return; }
        switch (e.Key)
        {
            case Key.D1 or Key.NumPad1: SetMode(EditorMode.Design); break;
            case Key.D2 or Key.NumPad2: SetMode(EditorMode.Logic); break;
            case Key.D3 or Key.NumPad3: ToggleTry(); break;
            case Key.Escape when session.Trying: ToggleTry(); break;
            case Key.Escape: session.Select(null); break;
            default: return;
        }
        e.Handled = true;
    }

    private void KeyReleased(object sender, KeyEventArgs e)
    {
        if (drag is { } current) DragTo(new Point(current.LastX, current.LastY), Keyboard.Modifiers);
        if (!SettingsOpen && !WelcomeOpen && ToolKey(e.Key, down: false)) e.Handled = true;
    }

    // Undo and redo (Ctrl+Z, Ctrl+Y, Ctrl+Shift+Z), the arrows (1 px, Shift 10 px, as PopkaStudio main.js) and Esc
    // during a drag. Not in a text field; nothing while a drag is under way but Esc. Public for the tests.
    public bool EditKey(Key key, ModifierKeys modifiers)
    {
        if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase) return false;
        if (drag is not null) { if (key == Key.Escape) CancelDrag(); return true; }
        if (marquee is not null) { if (key == Key.Escape) EndMarquee(commit: false); return true; }
        bool ctrl = modifiers == ModifierKeys.Control, ctrlShift = modifiers == (ModifierKeys.Control | ModifierKeys.Shift);
        if (ctrl && key == Key.Z) { session.Undo(); return true; }
        if ((ctrl && key == Key.Y) || (ctrlShift && key == Key.Z)) { session.Redo(); return true; }
        if (session.CanEdit && ctrl && key == Key.A) { session.SelectAll(); return true; }
        if (session.CanEdit && session.Selection is not null)
        {
            if (ctrl && key == Key.D) { session.DuplicateSelection(); return true; }
            if (modifiers == ModifierKeys.None && key == Key.Delete) { session.DeleteSelection(); return true; }
        }
        if (modifiers is not (ModifierKeys.None or ModifierKeys.Shift) || !session.CanEdit || session.Selection is null) return false;
        int step = modifiers == ModifierKeys.Shift ? 10 : 1;
        (int dx, int dy) = key switch
        {
            Key.Left => (-step, 0), Key.Right => (step, 0), Key.Up => (0, -step), Key.Down => (0, step), _ => (0, 0)
        };
        if (dx == 0 && dy == 0) return false;
        CommitGeometry(() => session.Nudge(dx, dy));
        return true;
    }

    private void CommitGeometry(Action change)
    {
        committingGeometry = true;
        try { change(); }
        finally { committingGeometry = false; }
    }

    // ---------- The bottom bar's tools ----------

    // V and H choose Move and Hand; Space holds Hand while it is down, then Move (or Hand) is back, as in Figma.
    // Not in a text field and not in Try (Try's mouse is a finger). Public for the tests, which have no keyboard.
    public bool ToolKey(Key key, bool down, bool repeat = false)
    {
        if (session.Trying || Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase) return false;
        switch (key)
        {
            case Key.V when down: MoveTool.IsChecked = true; return true;
            case Key.H when down: HandTool.IsChecked = true; return true;
            case Key.B when down && session.CanEdit: ButtonTool.IsChecked = true; return true;
            case Key.T when down && session.CanEdit: LabelTool.IsChecked = true; return true;
            case Key.R when down && session.CanEdit: ShapeTool.IsChecked = true; return true;
            case Key.S when down && session.CanEdit: SliderTool.IsChecked = true; return true;
            case Key.L when down && session.Mode == EditorMode.Logic: LinkTool.IsChecked = true; return true;
            case Key.Escape when down && (createKind is not null || linkTool):
                placement = null; linkSource = null; gesturePointer = null; Surface.ReleaseMouseCapture(); MoveTool.IsChecked = true; Surface.Invalidate(); return true;
            case Key.Space:
                if (repeat) return true;
                spaceHand = down;
                ShowTool();
                return true;
            default: return false;
        }
    }

    private void ToolChecked(object sender, RoutedEventArgs e)
    {
        handTool = sender == HandTool;
        createKind = sender == ButtonTool ? "button" : sender == LabelTool ? "label" : sender == ShapeTool ? "shape" : sender == SliderTool ? "slider" : null;
        linkTool = sender == LinkTool;
        ShowTool();
    }

    // Hand: the view moves under the mouse and nothing is outlined. WPF has no open hand; SizeAll says "moves".
    private void ShowTool()
    {
        Surface.Cursor = Hand ? Cursors.SizeAll : (createKind is not null || linkTool) && !session.Trying ? Cursors.Cross : null;
        if ((Hand || createKind is not null || linkTool) && hover is not null) { hover = null; Surface.Invalidate(); }
    }

    // What the bar shows (for tests)
    public string ActiveTool => session.Trying ? "Move" : Hand ? "Hand" : createKind ?? (linkTool ? "Link" : "Move");
    public bool ToolBarShown => ToolBar.Visibility == Visibility.Visible;
    public string ModeTools => DesignTools.Visibility == Visibility.Visible ? "Design" : LogicTools.Visibility == Visibility.Visible ? "Logic" : "";

    // ---------- The canvas ----------

    private void SurfaceDown(object sender, MouseButtonEventArgs e)
    {
        Surface.Focus();
        var at = e.GetPosition(Surface);
        if (e.ChangedButton == MouseButton.Middle) { StartPan(at); return; }
        if (e.ChangedButton != MouseButton.Left) return;
        if (Hand) { StartPan(at); return; }
        if (session.CanEdit && createKind is { } kind)
        {
            if (SceneLayout.Hit(session, camera, at.X, at.Y) is { } placementSpot)
            {
                if (session.ActiveScreen != placementSpot.Screen.Key) session.ShowScreen(placementSpot.Screen.Key);
                placement = (kind, placementSpot.Screen.Key, new Point(placementSpot.X, placementSpot.Y), at);
                gesturePointer = at;
                Surface.CaptureMouse();
                Surface.Invalidate();
            }
            return;
        }
        if (!session.Trying && linkTool)
        {
            if (SceneLayout.Hit(session, camera, at.X, at.Y) is { } source &&
                EditorSession.HitTest(source.Screen, source.X, source.Y) is { } sourceKey && session.Layer(sourceKey)?.Kind == "button")
            {
                session.Select(sourceKey);
                linkSource = sourceKey;
                gesturePointer = at;
                Surface.CaptureMouse();
                Surface.Invalidate();
            }
            return;
        }
        // The selected layer's corners and sides resize it, even where they stand outside the screen
        if (SceneLayout.GripAt(session, camera, at.X, at.Y) is var grip && grip != Grip.None)
        {
            StartDrag(session.Selection!, grip, at);
            return;
        }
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

    // The Move tool's press. Public with MarqueeTo and EndMarquee for the tests, as StartDrag below.
    public void Press(Point at, ModifierKeys modifiers, bool twice = false)
    {
        bool shift = modifiers.HasFlag(ModifierKeys.Shift);
        var action = SelectionTool.Press(session, camera, at.X, at.Y, twice, shift);
        switch (action)
        {
            case SelectionAction.Move or SelectionAction.MoveOrToggle or SelectionAction.MoveOrSelect:
                StartDrag(session.Selection!, Grip.None, at);
                pressed = action;
                break;
            case SelectionAction.Marquee:
                marquee = new MarqueeTool(session, camera, at.X, at.Y, shift);
                Surface.CaptureMouse();
                break;
            case SelectionAction.Pan: StartPan(at); break;
            case SelectionAction.FocusScreen: FocusScreen(); break;
        }
    }

    private void SurfaceMove(object sender, MouseEventArgs e)
    {
        var at = e.GetPosition(Surface);
        if (panFrom is { } from)
        {
            camera = camera with { X = camera.X + at.X - from.X, Y = camera.Y + at.Y - from.Y };
            panFrom = at;
            fitted = false;
            Surface.Invalidate();
            return;
        }
        if (session.Trying)
        {
            if (session.Pressed is not null)
            {
                var (x, y) = camera.ToWorld(at.X, at.Y);  // Try shows its page at the world's origin
                session.TryMove(x, y);
            }
            return;
        }
        if (drag is not null) { DragTo(at, Keyboard.Modifiers); return; }
        if (marquee is not null) { MarqueeTo(at); return; }
        if (placement is not null || linkSource is not null) { gesturePointer = at; Surface.Invalidate(); return; }
        if (Hand || createKind is not null || linkTool) return;
        Surface.Cursor = GripCursor(SceneLayout.GripAt(session, camera, at.X, at.Y));
        var hit = SceneLayout.Hit(session, camera, at.X, at.Y);
        var over = hit is { } h ? EditorSession.HitTest(h.Screen, h.X, h.Y) : null;
        if (over != hover)
        {
            hover = over;
            Surface.Invalidate();
        }
    }

    private void SurfaceUp(object sender, MouseButtonEventArgs e)
    {
        if (panFrom is not null) { panFrom = null; Surface.ReleaseMouseCapture(); return; }
        if (drag is not null)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                DragTo(e.GetPosition(Surface), Keyboard.Modifiers);
                Release();
            }
            return;
        }
        if (marquee is not null)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                MarqueeTo(e.GetPosition(Surface));
                EndMarquee();
            }
            return;
        }
        if (placement is { } add && e.ChangedButton == MouseButton.Left)
        {
            placement = null;
            gesturePointer = null;
            Surface.ReleaseMouseCapture();
            var at = e.GetPosition(Surface);
            double dx = (at.X - add.ViewFrom.X) / camera.Scale, dy = (at.Y - add.ViewFrom.Y) / camera.Scale;
            bool click = (at - add.ViewFrom).Length < DragThreshold;
            var rect = PlacementRect(add.Kind, add.From, new Point(add.From.X + dx, add.From.Y + dy), click);
            if (session.CanEdit && session.ActiveScreen == add.Screen) session.AddLayer(add.Kind, rect);
            MoveTool.IsChecked = true;
            Surface.Invalidate();
            return;
        }
        if (linkSource is { } source && e.ChangedButton == MouseButton.Left)
        {
            linkSource = null;
            gesturePointer = null;
            Surface.ReleaseMouseCapture();
            var at = e.GetPosition(Surface);
            if (SceneLayout.Hit(session, camera, at.X, at.Y) is { } target && target.Screen.Kind != ScreenKind.Offline)
                session.CreateLink(source, target.Screen.Key);
            MoveTool.IsChecked = true;
            Surface.Invalidate();
            return;
        }
        if (session.Trying && session.Pressed is not null) session.TryRelease();
        Surface.ReleaseMouseCapture();
    }

    private void SurfaceLeave(object sender, MouseEventArgs e)
    {
        if (hover is null) return;
        hover = null;
        Surface.Invalidate();
    }

    public PixelRect PlacementRect(string kind, Point from, Point to, bool click)
    {
        int Round(double n) => (int)Math.Round(n, MidpointRounding.AwayFromZero);
        int x = Math.Clamp(Round(click ? from.X : Math.Min(from.X, to.X)), 0, session.Size.Width - 1);
        int y = Math.Clamp(Round(click ? from.Y : Math.Min(from.Y, to.Y)), 0, session.Size.Height - 1);
        (int width, int height) = kind switch { "button" => (172, 66), "label" => (200, 48), "shape" => (160, 100), _ => (240, 40) };
        if (click)
        {
            x = Math.Min(x, Math.Max(0, session.Size.Width - width));
            y = Math.Min(y, Math.Max(0, session.Size.Height - height));
        }
        else
        {
            width = Math.Max(1, Round(Math.Max(from.X, to.X)) - x);
            height = Math.Max(1, Round(Math.Max(from.Y, to.Y)) - y);
        }
        return new(x, y, Math.Min(width, session.Size.Width - x), Math.Min(height, session.Size.Height - y));
    }

    // ---------- Move and resize (05-003) ----------

    // Public with DragTo and EndDrag for the tests, which have no mouse: the handlers call the same three.
    public void StartDrag(string key, Grip grip, Point at)
    {
        if (!session.CanEdit) return;
        CancelDrag();
        pressed = SelectionAction.None;
        drag = new MoveResizeTool(session, key, grip, at.X, at.Y);
        Surface.CaptureMouse();
    }

    public void DragTo(Point at, ModifierKeys modifiers)
    {
        if (drag is not { } tool || !tool.Update(camera, at.X, at.Y,
            modifiers.HasFlag(ModifierKeys.Shift), modifiers.HasFlag(ModifierKeys.Alt))) return;
        UpdateGeometryInspector(tool.Key, tool.Preview!.Rect);
        Surface.Invalidate();
    }

    private void UpdateGeometryInspector(string key, PixelRect rect)
    {
        if (session.Selection != key || InspectorSections.Count < 2) return;
        if (InspectorSections[0].Rows[0] is FieldPair position && InspectorSections[1].Rows[0] is FieldPair size)
        {
            position.UpdateValues(rect.X.ToString(CultureInfo.InvariantCulture), rect.Y.ToString(CultureInfo.InvariantCulture));
            size.UpdateValues(rect.Width.ToString(CultureInfo.InvariantCulture), rect.Height.ToString(CultureInfo.InvariantCulture));
        }
    }

    public void EndDrag() => FinishDrag(commit: true);

    // The button went up: a press that never became a drag was a click, and now it settles the selection.
    public void Release()
    {
        if (drag is not { } tool) return;
        bool click = tool.Preview is null;
        var action = pressed;
        EndDrag();
        if (!click) return;
        if (action == SelectionAction.MoveOrToggle) session.ToggleSelection(tool.Key);
        else if (action == SelectionAction.MoveOrSelect) session.Select(tool.Key);
    }

    public void MarqueeTo(Point at)
    {
        if (marquee?.Update(camera, at.X, at.Y) == true) Surface.Invalidate();
    }

    public void EndMarquee(bool commit = true)
    {
        if (marquee is not { } tool) return;
        marquee = null;  // first: the selection it makes refreshes the window
        if (commit) tool.Commit();
        Surface.ReleaseMouseCapture();
        Surface.Invalidate();
    }

    public bool Marqueeing => marquee is not null;

    private void CancelDrag() => FinishDrag(commit: false);

    private void FinishDrag(bool commit)
    {
        if (drag is not { } tool) return;
        drag = null;
        try
        {
            if (!commit || tool.Preview is { InGap: true })
                UpdateGeometryInspector(tool.Key, tool.Start);
            else if (tool.ChangesPage)
            {
                try { tool.Commit(); }
                catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException)
                {
                    UpdateGeometryInspector(tool.Key, tool.Start);
                    Warn(ex.Message);
                }
            }
            else CommitGeometry(tool.Commit);
        }
        finally
        {
            tool.Dispose();
            Surface.ReleaseMouseCapture();
            Surface.Invalidate();
        }
    }

    public SnapGuides Guides => drag?.Preview?.Guides ?? default;
    public bool Dragging => drag is not null;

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
        panFrom = at;
        Surface.CaptureMouse();
    }

    private void ZoomIn(object sender, RoutedEventArgs e) => ZoomAt(1.25, new Point(Surface.ActualWidth / 2, Surface.ActualHeight / 2));
    private void ZoomOut(object sender, RoutedEventArgs e) => ZoomAt(0.8, new Point(Surface.ActualWidth / 2, Surface.ActualHeight / 2));
    private void FitClick(object sender, RoutedEventArgs e) => Fit();

    // "Press → Audio", "Press → show Volume", "Release → hide Volume"
    public static string Describe(BehaviorStep step) => $"{step.Event} → " + step.Action switch
    {
        StudioAction.Navigate => step.Target,
        StudioAction.ShowPopup => Loc.Format("Show", step.Target),
        _ => Loc.Format("Hide", step.Target)
    };

    // ---------- The left card ----------

    private bool popupsOpen = true;
    private GridLength[]? bodyRows;

    // Screens as PopkaStudio's tree: the pages (the start page with a house), the popups in a group behind a twist,
    // the Offline Page when it is on.
    private List<SideRow> ScreenTree()
    {
        string start = session.Document.Behavior?.StartPage ?? session.Screens[0].Key;
        var rows = session.Screens.Where(s => s.Kind == ScreenKind.Page)
            .Select(s => new SideRow(s.Key, s.Name, Glyph(s.Key == start ? "IconHome" : "IconPage"), 0, s.Key == session.ActiveScreen)).ToList();
        var popups = session.Screens.Where(s => s.Kind == ScreenKind.Popup).ToList();
        if (popups.Count > 0)
        {
            rows.Add(new SideRow(null, "Popup", Glyph("IconGroup"), 0, false) { Twist = popupsOpen ? 0 : -90 });
            if (popupsOpen)
                rows.AddRange(popups.Select(s => new SideRow(s.Key, s.Name, Glyph("IconPopup"), 1, s.Key == session.ActiveScreen)));
        }
        rows.AddRange(session.Screens.Where(s => s.Kind == ScreenKind.Offline)
            .Select(s => new SideRow(s.Key, s.Name, Glyph("IconOffline"), 0, s.Key == session.ActiveScreen)));
        return rows;
    }

    private System.Windows.Media.Geometry Glyph(string key) => (System.Windows.Media.Geometry)FindResource(key);

    private System.Windows.Media.Geometry KindIcon(string kind) => Glyph(kind switch
    {
        "button" => "IconButton",
        "label" => "IconLabel",
        "shape" => "IconShape",
        "slider" => "IconSlider",
        _ => "IconUnknown"
    });

    // Try: the card keeps only its head (studio.css body[data-mode="try"] .card > :not(.card-head)).
    private void ShowLeftBody(bool show)
    {
        var defs = LeftGrid.RowDefinitions;
        bool shown = Folders.Visibility == Visibility.Visible;
        if (show == shown) return;
        // The line stays where it was let go (PopkaStudio initSplit): the heights are kept when Try hides the body
        if (!show) bodyRows = defs.Skip(1).Select(d => d.Height).ToArray();
        if (bodyRows is null) return;
        for (int i = 1; i < defs.Count; i++)
        {
            defs[i].Height = show ? bodyRows[i - 1] : new GridLength(0);
            defs[i].MinHeight = show && i is 2 or 4 ? 80 : 0;
        }
        foreach (UIElement part in new UIElement[] { Folders, ScreensPanel, Split, LayersPanel })
            part.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        LeftPanel.VerticalAlignment = show && !Folded(LeftPanel) ? VerticalAlignment.Stretch : VerticalAlignment.Top;
    }

    private void ScreenRowClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not SideRow row) return;
        if (row.Key is null)
        {
            popupsOpen = !popupsOpen;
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

    // The list as Figma's layers: Ctrl adds or takes out a layer, Shift selects the rows from the main layer to this one.
    public void PickLayer(string key, ModifierKeys modifiers)
    {
        if (session.CanEdit && modifiers.HasFlag(ModifierKeys.Shift) && session.Selection is { } main)
        {
            var keys = session.Screen(session.ActiveScreen).Layers.Select(layer => layer.Key).ToList();
            int from = keys.IndexOf(main), to = keys.IndexOf(key);
            if (from >= 0 && to >= 0)
            {
                // The row the range began at stays the main one, so the next Shift+click stretches the same range
                session.SelectMany(keys.GetRange(Math.Min(from, to), Math.Abs(to - from) + 1), main);
                return;
            }
        }
        if (session.CanEdit && modifiers.HasFlag(ModifierKeys.Control)) session.ToggleSelection(key);
        else session.Select(key);
    }

    // ---------- Files ----------

    // The session's document, not the file: once the editor gets edit commands, their result is what is exported.
    private void ExportClick(object sender, RoutedEventArgs e) =>
        new ExportWindow(session.Document, path) { Owner = this, Icon = Icon }.ShowDialog();
}
