using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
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
    private bool updating;

    public EditorWindow() : this(Path.Combine(AppContext.BaseDirectory, "Samples", "Home.json")) { }

    public EditorWindow(string file)
    {
        InitializeComponent();
#if COMMUNITY
        ExportButton.IsEnabled = false;
        ExportButton.Opacity = 0.45;
        ToolTipService.SetShowOnDisabled(ExportButton, true);
#endif
        Loc.Instance.Language = settings.Language;
        Loc.Instance.PropertyChanged += (_, _) => { if (session is not null) Refresh(); };
        FitToScreen();
        SourceInitialized += (_, _) => DarkCaption();
        Open(file);
        Surface.Paint += Paint;
        Surface.SizeChanged += (_, _) => { if (fitted) Fit(); };
        PreviewKeyDown += KeyPressed;
    }

    public EditorSession Session => session;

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
        RightPanel.Visibility = session.Trying ? Visibility.Collapsed : Visibility.Visible;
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
        ScreenRows.ItemsSource = ScreenTree();
        LayersTitle.Text = session.Screen(session.ActiveScreen).Name;
        // The front layer on top, as PopkaStudio's list
        LayerRows.ItemsSource = session.Screen(session.ActiveScreen).Layers.Reverse()
            .Select(l => new SideRow(l.Key, l.Name, KindIcon(l.Kind), 0, l.Key == session.Selection)).ToList();

        var layer = session.Layer(session.Selection);
        Nothing.Visibility = layer is null ? Visibility.Visible : Visibility.Collapsed;
        Properties.Visibility = layer is null ? Visibility.Collapsed : Visibility.Visible;
        if (layer is not null)
        {
            NameValue.Text = layer.Name;
            KindValue.Text = layer.Kind;
            ObjectValue.Text = layer.Data["objectId"]?.ToString() ?? "—";
            ControlValue.Text = layer.Data["controlId"]?.ToString() ?? "—";
            PlaceValue.Text = $"{layer.X}, {layer.Y}";
            SizeValue.Text = $"{layer.Width} × {layer.Height}";
        }
        List<string> behavior = layer is { Kind: "button" } ? session.BehaviorOf(layer.Key).Select(Describe).ToList() : [];
        BehaviorBlock.Visibility = layer is { Kind: "button" } ? Visibility.Visible : Visibility.Collapsed;
        BehaviorRows.ItemsSource = behavior;
        BehaviorNote.Text = behavior.Count == 0
            ? Loc.T("NoActions")
            : session.Mode == EditorMode.Design ? Loc.T("OpensLogic") : "";

        string file = path is null ? "" : Path.GetFileName(path);
        Status.Text = session.Trying
            ? Loc.Format("TryStatus", session.Screen(session.TryPage!).Name + (session.TryPopup is { } p ? $" + {session.Screen(p).Name}" : ""))
            : $"{file} · {session.Size.Width} × {session.Size.Height}";
        ZoomValue.Content = $"{Math.Round(camera.Scale * 100)}%";
        updating = false;
        Surface.InvalidateVisual();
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
        SettingsPopup.IsOpen = !SettingsPopup.IsOpen;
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
        Surface.InvalidateVisual();
    }

    // The floating panels cover the field: the fit keeps the screen clear of them.
    private Insets Covered() => session.Trying
        ? new Insets(0, 62, 0, 52)
        : new Insets(280, 62, 284, 52);

    private void Fit()
    {
        if (Surface.ActualWidth <= 0) return;
        camera = SceneLayout.Fit(session, Surface.ActualWidth, Surface.ActualHeight, Covered());
        fitted = true;
        ZoomValue.Content = $"{Math.Round(camera.Scale * 100)}%";
        Surface.InvalidateVisual();
    }

    private void ZoomAt(double factor, Point at)
    {
        double scale = Math.Clamp(camera.Scale * factor, 0.05, 8);
        double k = scale / camera.Scale;
        camera = new Camera(scale, at.X - (at.X - camera.X) * k, at.Y - (at.Y - camera.Y) * k);
        fitted = false;
        ZoomValue.Content = $"{Math.Round(camera.Scale * 100)}%";
        Surface.InvalidateVisual();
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
    private void BehaviorClick(object sender, RoutedEventArgs e)
    {
        if (session.Mode == EditorMode.Design) SetMode(EditorMode.Logic);
    }

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.O) { OpenClick(this, e); e.Handled = true; return; }
        if (Keyboard.Modifiers != ModifierKeys.None) return;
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

    // ---------- The canvas ----------

    private void SurfaceDown(object sender, MouseButtonEventArgs e)
    {
        Surface.Focus();
        var at = e.GetPosition(Surface);
        if (e.ChangedButton == MouseButton.Middle) { StartPan(at); return; }
        if (e.ChangedButton != MouseButton.Left) return;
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
    }

    private void SurfaceMove(object sender, MouseEventArgs e)
    {
        var at = e.GetPosition(Surface);
        if (panFrom is { } from)
        {
            camera = camera with { X = camera.X + at.X - from.X, Y = camera.Y + at.Y - from.Y };
            panFrom = at;
            fitted = false;
            Surface.InvalidateVisual();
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
        var hit = SceneLayout.Hit(session, camera, at.X, at.Y);
        var over = hit is { } h ? EditorSession.HitTest(h.Screen, h.X, h.Y) : null;
        if (over != hover)
        {
            hover = over;
            Surface.InvalidateVisual();
        }
    }

    private void SurfaceUp(object sender, MouseButtonEventArgs e)
    {
        if (panFrom is not null) { panFrom = null; Surface.ReleaseMouseCapture(); return; }
        if (session.Trying && session.Pressed is not null) session.TryRelease();
        Surface.ReleaseMouseCapture();
    }

    private void SurfaceLeave(object sender, MouseEventArgs e)
    {
        if (hover is null) return;
        hover = null;
        Surface.InvalidateVisual();
    }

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

    private void ExportClick(object sender, RoutedEventArgs e)
    {
#if !COMMUNITY
        var window = new ExportWindow { Owner = this };
        if (path is not null) window.SourcePath.Text = path;
        window.ShowDialog();
#endif
    }
}
