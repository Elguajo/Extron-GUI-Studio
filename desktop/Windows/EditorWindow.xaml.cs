using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
using Extron.Studio.Export;
using Microsoft.Win32;

namespace Extron.Studio.Windows;

// The editor: one canvas for Design and Logic, Try started from either (decision of 18.12.2026). The canvas is
// drawn by CanvasRenderer; everything it shows comes from EditorSession, so the window holds no document state.
// A row of the left card: a screen, the popup group (Key null) or a layer.
public sealed record SideRow(string? Key, string Name, System.Windows.Media.Geometry Icon, int Level, bool Selected)
{
    public double Twist { get; init; } = double.NaN;
    public Thickness Indent => new(8 + Level * 20, 0, 4, 0);
    public Visibility TwistVisibility => double.IsNaN(Twist) ? Visibility.Collapsed : Visibility.Visible;
    public double TwistAngle => double.IsNaN(Twist) ? 0 : Twist;
}

public partial class EditorWindow : Window
{
    private EditorSession session = null!;
    private readonly AppSettings settings = AppSettings.Current;
    private string? path;
    private Camera camera = new(1, 0, 0);
    private bool fitted = true;          // the view follows the window until the user zooms or pans
    private string? hover;
    private Point? panFrom;
    // The bottom bar's tool (04-006): Hand chosen, or Space held for a moment, as in Figma
    private bool handTool, spaceHand;
    private bool Hand => (handTool || spaceHand) && !session.Trying;
    private bool updating;
    // A move or resize under way (05-003): what is held, where the pointer went down and the rect it started from.
    // It becomes a gesture only once the pointer has gone 3 px, so a click that selects never moves anything.
    private sealed record Drag(string Key, Grip Grip, Point From, PixelRect Start)
    {
        public bool Started { get; set; }
    }
    private Drag? drag;
    private const double DragThreshold = 3;

    public EditorWindow() : this(Path.Combine(AppContext.BaseDirectory, "Samples", "Home.json")) { }

    public EditorWindow(string file)
    {
        InitializeComponent();
        IconStyleOptions.ItemsSource = AppIcons.Options;
        Icon = AppIcons.Find(settings.AppIcon).Image;
        IconStyleOptions.SelectedItem = AppIcons.Find(settings.AppIcon);
        // Export needs no ExporterKit since 05-001: Studio writes the GDL itself; the kit path stays in the
        // export window for comparison until stage 09.
        Loc.Instance.Language = settings.Language;
        Loc.Instance.PropertyChanged += (_, _) => { if (session is not null) Refresh(); };
        FitToScreen();
        SourceInitialized += (_, _) => DarkCaption();
        Open(file);
        Surface.Paint += Paint;
        Surface.SizeChanged += (_, _) => { if (fitted) Fit(); };
        PreviewKeyDown += KeyPressed;
        PreviewKeyUp += KeyReleased;
        Deactivated += (_, _) => { if (spaceHand) { spaceHand = false; ShowTool(); } };
        // Another window took the mouse mid-drag: the drag ends where it is, as one step
        Surface.LostMouseCapture += (_, _) => { if (drag is not null) EndDrag(); };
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

    public void Open(string file)
    {
        var document = StudioDocument.Read(File.ReadAllText(file));
        session = new EditorSession(document);
        session.Changed += Refresh;
        path = file;
        hover = null;
        settings.LastProject = Path.GetFullPath(file);
        settings.Save();
        Fit();
        Refresh();
    }

    // ---------- What the window shows ----------

    private void Refresh()
    {
        updating = true;
        DesignMode.IsChecked = session.Mode == EditorMode.Design;
        LogicMode.IsChecked = session.Mode == EditorMode.Logic;
        TryButton.Content = Loc.T(session.Trying ? "Stop" : "Try");
        ShowLeftBody(!session.Trying);

        ProjectName.Text = session.Document.Snapshot()["name"]?.GetValue<string>() ?? "";
        AddCount.Text = "4";
        PanelTile.Content = session.Document.Snapshot()["profile"]?.GetValue<string>() switch
        {
            "tlp-pro-1025m" => "1025M",
            "tlp-pro-300m-portrait" => "300M",
            var other => other ?? ""
        };
        PanelTile.ToolTip = Loc.Format("PanelTip", session.Size.Width, session.Size.Height);
        PanelName.Text = "TLP Pro " + PanelTile.Content;
        PanelButton.ToolTip = Loc.Format("PanelButtonTip", PanelName.Text, session.Size.Width, session.Size.Height);
        ScreenRows.ItemsSource = ScreenTree();
        LayersTitle.Text = session.Screen(session.ActiveScreen).Name;
        // The front layer on top, as PopkaStudio's list
        LayerRows.ItemsSource = session.Screen(session.ActiveScreen).Layers.Reverse()
            .Select(l => new SideRow(l.Key, l.Name, KindIcon(l.Kind), 0, l.Key == session.Selection)).ToList();

        var layer = session.Layer(session.Selection);
        var screen = session.Screen(session.ActiveScreen);
        // In Try the card is its head alone, as PopkaStudio's .right.bare. With nothing selected it shows the screen
        // and the project, as Figma's right panel shows the page (a departure from PopkaStudio, which shows the head alone)
        Props.Visibility = session.Trying ? Visibility.Collapsed : Visibility.Visible;
        List<BehaviorRow> behavior;
        if (layer is not null)
        {
            PropsIcon.Data = KindIcon(layer.Kind);
            PropsTitle.Text = layer.Name;
            string kind = Loc.T("Kind." + layer.Kind);
            PropsKind.Text = $"{(kind.StartsWith("Kind.", StringComparison.Ordinal) ? layer.Kind : kind)} · {screen.Name}";
            PropSections.ItemsSource = Inspector.Design(layer);
            CodeSections.ItemsSource = Inspector.Code(layer);
            ShowCode(Inspector.Json(layer.Data));
            behavior = layer.Kind == "button" ? session.BehaviorOf(layer.Key).Select(s => new BehaviorRow(Describe(s))).ToList() : [];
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
            PropSections.ItemsSource = Inspector.ScreenDesign(session, screen, PanelName.Text);
            CodeSections.ItemsSource = Inspector.ScreenCode(session, screen);
            ShowCode(Inspector.Json(screen.Page));
            // The links that lead here ("Громкость · Press → show Volume"): a row selects that button
            behavior = session.LinksTo(screen.Key).Select(link => new BehaviorRow(
                $"{session.Layer(link.Source)?.Name ?? link.Source} · {Describe(new BehaviorStep(link.Event, link.Action, screen.Name))}", link.Source)).ToList();
            BehaviorBlock.Visibility = Visibility.Visible;
            BehaviorTitle.Text = Loc.T("OpenedByHead");
            BehaviorNote.Text = behavior.Count > 0 ? Loc.T("SelectsSource") : start ? Loc.T("StartOpensFirst") : Loc.T("NothingOpens");
        }
        PropSections.ToolTip = Loc.T("ReadOnlyTip");
        BehaviorRows.ItemsSource = behavior;
        bool logic = session.Mode == EditorMode.Logic;
        PropertiesBody.Visibility = logic ? Visibility.Collapsed : Visibility.Visible;
        CodeBody.Visibility = logic ? Visibility.Visible : Visibility.Collapsed;

        string file = path is null ? "" : Path.GetFileName(path);
        Status.Text = session.Trying
            ? Loc.Format("TryStatus", session.Screen(session.TryPage!).Name + (session.TryPopup is { } p ? $" + {session.Screen(p).Name}" : ""))
            : $"{file} · {session.Size.Width} × {session.Size.Height}";
        ZoomValue.Content = $"{Math.Round(camera.Scale * 100)}%";
        // The bottom bar: hidden in Try (Status takes its place); its tools follow the mode, as Figma's in Dev Mode
        ToolBar.Visibility = session.Trying ? Visibility.Collapsed : Visibility.Visible;
        DesignTools.Visibility = logic ? Visibility.Collapsed : Visibility.Visible;
        LogicTools.Visibility = logic ? Visibility.Visible : Visibility.Collapsed;
        StatusCard.Margin = new Thickness(0, 0, 0, session.Trying ? 12 : 64);
        ShowTool();
        updating = false;
        Surface.Invalidate();
    }

    // The right card's head line as shown ("Mute | Button · Home"), null while the card is its head alone (for tests)
    public string? InspectorLine => Props.Visibility == Visibility.Visible ? $"{PropsTitle.Text} | {PropsKind.Text}" : null;

    // What the two tabs hold for the selection (for tests)
    public IReadOnlyList<InspectorSection> InspectorSections => PropSections.ItemsSource as IReadOnlyList<InspectorSection> ?? [];
    public IReadOnlyList<InspectorSection> CodeValues => CodeSections.ItemsSource as IReadOnlyList<InspectorSection> ?? [];
    public string InspectorCode { get; private set; } = "";
    public IReadOnlyList<BehaviorRow> BehaviorLines => BehaviorRows.ItemsSource as IReadOnlyList<BehaviorRow> ?? [];

    // Logic shows the code (Dev Mode), Design the properties
    public bool CodeShown => Props.Visibility == Visibility.Visible && CodeBody.Visibility == Visibility.Visible;

    // Dev Mode's code block: keys, strings, numbers and literals each in their colour
    private static readonly Dictionary<CodeKind, System.Windows.Media.Brush> CodeBrushes = new()
    {
        [CodeKind.Plain] = Frozen("#9C9DA4"),
        [CodeKind.Key] = Frozen("#8FB6FF"),
        [CodeKind.Text] = Frozen("#E9B98A"),
        [CodeKind.Number] = Frozen("#A8D8A0"),
        [CodeKind.Literal] = Frozen("#D3A6F2"),
    };

    private static System.Windows.Media.Brush Frozen(string hex)
    {
        var brush = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private void ShowCode(IReadOnlyList<(string Text, CodeKind Kind)> tokens)
    {
        InspectorCode = Inspector.Text(tokens);
        CodeText.Inlines.Clear();
        foreach (var (text, kind) in tokens)
            CodeText.Inlines.Add(new System.Windows.Documents.Run(text) { Foreground = CodeBrushes[kind] });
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

    private void Paint(SkiaSharp.SKCanvas canvas) =>
        CanvasRenderer.Draw(canvas, session, camera, settings.HoverOutline ? hover : null, settings.DottedGrid);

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
        if (!show) { SettingsButton.Focus(); return; }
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
        : new Insets(280, 62, 300, 104);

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

    private void SetMode(EditorMode mode)
    {
        session.SetMode(mode);
        Fit();
    }

    private void ToggleTry()
    {
        if (session.Trying)
        {
            session.StopTry();
            Fit();
            return;
        }
        try
        {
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
        if ((sender as FrameworkElement)?.DataContext is BehaviorRow { Source: { } source }) session.Select(source);
        else if (session.Mode == EditorMode.Design) SetMode(EditorMode.Logic);
    }

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        // Settings: Ctrl+, opens and closes it; while open, Esc closes it and the editor's keys wait (the selection stays)
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.OemComma) { if (SettingsOpen) ShowSettings(false); else SettingsClick(this, e); e.Handled = true; return; }
        if (SettingsOpen) { if (e.Key == Key.Escape) { ShowSettings(false); e.Handled = true; } return; }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.O) { OpenClick(this, e); e.Handled = true; return; }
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
        if (!SettingsOpen && ToolKey(e.Key, down: false)) e.Handled = true;
    }

    // Undo and redo (Ctrl+Z, Ctrl+Y, Ctrl+Shift+Z), the arrows (1 px, Shift 10 px, as PopkaStudio main.js) and Esc
    // during a drag. Not in a text field; nothing while a drag is under way but Esc. Public for the tests.
    public bool EditKey(Key key, ModifierKeys modifiers)
    {
        if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase) return false;
        if (drag is not null) { if (key == Key.Escape) CancelDrag(); return true; }
        bool ctrl = modifiers == ModifierKeys.Control, ctrlShift = modifiers == (ModifierKeys.Control | ModifierKeys.Shift);
        if (ctrl && key == Key.Z) { session.Undo(); return true; }
        if ((ctrl && key == Key.Y) || (ctrlShift && key == Key.Z)) { session.Redo(); return true; }
        if (modifiers is not (ModifierKeys.None or ModifierKeys.Shift) || !session.CanEdit || session.Selection is null) return false;
        int step = modifiers == ModifierKeys.Shift ? 10 : 1;
        (int dx, int dy) = key switch
        {
            Key.Left => (-step, 0), Key.Right => (step, 0), Key.Up => (0, -step), Key.Down => (0, step), _ => (0, 0)
        };
        if (dx == 0 && dy == 0) return false;
        session.Nudge(dx, dy);
        return true;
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
        ShowTool();
    }

    // Hand: the view moves under the mouse and nothing is outlined. WPF has no open hand; SizeAll says "moves".
    private void ShowTool()
    {
        Surface.Cursor = Hand ? Cursors.SizeAll : null;
        if (Hand && hover is not null) { hover = null; Surface.Invalidate(); }
    }

    // What the bar shows (for tests)
    public string ActiveTool => Hand ? "Hand" : "Move";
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
        // The selected layer's corners and sides resize it, even where they stand outside the screen
        if (SceneLayout.GripAt(session, camera, at.X, at.Y) is var grip && grip != Grip.None)
        {
            StartDrag(session.Selection!, grip, at);
            return;
        }
        var hit = SceneLayout.Hit(session, camera, at.X, at.Y);
        if (session.Trying)
        {
            if (hit is { } h) { session.TryPress(h.X, h.Y); Surface.CaptureMouse(); }
            return;
        }
        if (hit is not { } spot)
        {
            if (session.Mode == EditorMode.Logic) StartPan(at); else session.Select(null);
            return;
        }
        // A double click on a screen in Logic opens it in Design (PopkaStudio: Map → Edit)
        if (e.ClickCount == 2 && session.Mode == EditorMode.Logic)
        {
            if (session.Selection is null || session.OwnerOf(session.Selection)?.Key != spot.Screen.Key) session.ShowScreen(spot.Screen.Key);
            SetMode(EditorMode.Design);
            return;
        }
        var key = EditorSession.HitTest(spot.Screen, spot.X, spot.Y);
        if (key is not null) session.Select(key);
        else session.ShowScreen(spot.Screen.Key);
        if (key is not null && session.CanEdit) StartDrag(key, Grip.None, at);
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
        if (Hand) return;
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
        if (drag is not null) { EndDrag(); return; }
        if (session.Trying && session.Pressed is not null) session.TryRelease();
        Surface.ReleaseMouseCapture();
    }

    private void SurfaceLeave(object sender, MouseEventArgs e)
    {
        if (hover is null) return;
        hover = null;
        Surface.Invalidate();
    }

    // ---------- Move and resize (05-003) ----------

    // Public with DragTo and EndDrag for the tests, which have no mouse: the handlers call the same three.
    public void StartDrag(string key, Grip grip, Point at)
    {
        drag = new Drag(key, grip, at, session.RectOf(key));
        Surface.CaptureMouse();
    }

    // The pointer's way in panel pixels is the view's divided by the zoom; LayerGeometry rounds the result, so the
    // rect is whole at any zoom. Shift: one axis for a move, the proportions for a resize; Alt: from the centre.
    public void DragTo(Point at, ModifierKeys modifiers)
    {
        if (drag is not { } d) return;
        double vx = at.X - d.From.X, vy = at.Y - d.From.Y;
        if (!d.Started)
        {
            if (Math.Abs(vx) < DragThreshold && Math.Abs(vy) < DragThreshold) return;
            session.BeginGesture();
            d.Started = true;
        }
        double dx = vx / camera.Scale, dy = vy / camera.Scale;
        bool shift = modifiers.HasFlag(ModifierKeys.Shift), alt = modifiers.HasFlag(ModifierKeys.Alt);
        var rect = d.Grip == Grip.None
            ? LayerGeometry.Move(d.Start, dx, dy, oneAxis: shift)
            : LayerGeometry.Resize(d.Start, d.Grip, dx, dy, keepRatio: shift, fromCenter: alt);
        session.SetRect(d.Key, rect);
    }

    public void EndDrag()
    {
        var d = drag;
        drag = null;
        Surface.ReleaseMouseCapture();
        if (d?.Started == true) session.EndGesture();
    }

    // Esc puts the layer back where the drag began; the gesture then leaves no step.
    private void CancelDrag()
    {
        if (drag is { Started: true } d) session.SetRect(d.Key, d.Start);
        EndDrag();
    }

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
        LeftPanel.VerticalAlignment = show ? VerticalAlignment.Stretch : VerticalAlignment.Top;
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
        if (session.Mode == EditorMode.Design) Fit();
    }

    private void LayerRowClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is SideRow { Key: { } key }) session.Select(key);
    }

    // ---------- Files ----------

    private void OpenClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = Loc.T("Filter"), InitialDirectory = Path.GetDirectoryName(path) };
        if (dialog.ShowDialog(this) != true) return;
        try { Open(dialog.FileName); }
        catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or System.Text.Json.JsonException or IOException)
        {
            MessageBox.Show(this, ex.Message, Loc.T("Open").TrimEnd('…'), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // The session's document, not the file: once the editor gets edit commands, their result is what is exported.
    private void ExportClick(object sender, RoutedEventArgs e) =>
        new ExportWindow(session.Document, path) { Owner = this, Icon = Icon }.ShowDialog();
}
