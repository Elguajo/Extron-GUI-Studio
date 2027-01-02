using System.ComponentModel;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Editor.Canvas;
using Editor.Core;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;

namespace Editor.Windows;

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
        var (was, drawn) = (Row, Icon);
        (Row, Icon) = (row, icon);
        // Only what differs: another page gives every row in sight another layer, and each binding told costs time (05-145)
        Tell(nameof(Row));
        if (!ReferenceEquals(drawn, icon)) Tell(nameof(Icon));
        bool head = (was.Group is null) != (row.Group is null);
        if (was.Name != row.Name) Tell(nameof(Name));
        if (was.Name != row.Name || head) Tell(nameof(Spoken));
        if (head) { Tell(nameof(NameField)); Tell(nameof(FoldVisibility)); }
        if (was.Note != row.Note) Tell(nameof(Note));
        if ((was.Note is null) != (row.Note is null)) Tell(nameof(NoteVisibility));
        if (was.Gutter != row.Gutter || was.Level != row.Level) Tell(nameof(Indent));
        if (head || was.Open != row.Open) { Tell(nameof(TwistVisibility)); Tell(nameof(TwistAngle)); }
        if (was.Key != row.Key) Tell(nameof(Key));
        if (was.Selected != row.Selected) Tell(nameof(Selected));
    }

    private void Tell(string property) => PropertyChanged?.Invoke(this, new(property));

    public string? Key => Row.Key;
    public string Name => Row.Name;
    public string NameField => Row.Group is null ? "name" : InspectorModel.GroupName;  // what typing over the name changes
    public string Spoken => Row.Group is null ? Name : Loc.Format("GroupRow", Name);
    public string? Note => Row.Note;
    public Visibility NoteVisibility => Row.Note is null ? Visibility.Collapsed : Visibility.Visible;
    public Visibility FoldVisibility => Row.Group is null ? Visibility.Collapsed : Visibility.Visible;
    // The name is being typed over in the row itself (05-134)
    public bool Naming
    {
        get => naming;
        internal set { naming = value; PropertyChanged?.Invoke(this, new(nameof(Naming))); }
    }
    private bool naming;
    public bool Selected => Row.Selected;
    public Thickness Indent => new(9 + (Row.Gutter ? 12 : 0) + Row.Level * 20, 0, 5, 0);
    public Visibility TwistVisibility => Row.Open is null || Row.Group is not null ? Visibility.Collapsed : Visibility.Visible;
    public double TwistAngle => Row.Open == false ? -90 : 0;
    // What a screen reader says for the row: the list asks each item for it. The house on the start page has no words.
    public override string ToString() => Row.Kind == "start" ? $"{Name}, {Loc.T("StartPageNote")}" : Spoken;
}

public partial class EditorWindow : Window
{
    private EditorSession session = null!;
    private LayerList layerList = null!;
    private ScreenList screenList = null!;
    private InspectorModel inspector = null!;
    private readonly AppSettings settings = AppSettings.Current;
    private Camera seen = new(1, 0, 0);
    private Camera camera { get => seen; set { seen = value; words?.Place(); } }  // words being typed go with the view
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
    private readonly FieldEditor fields;  // the typing in the fields of the inspector and the Control Panel
    // The gesture under way, at most one. BeginTool starts it, EndTool is the only way out.
    private ICanvasTool? tool;
    private MoveResizeTool? drag => tool as MoveResizeTool;
    private bool committingGeometry;
    private const double DragThreshold = MoveResizeTool.Threshold;

    public EditorWindow() : this(Path.Combine(AppContext.BaseDirectory, "Samples", "Home.json")) { }

    public EditorWindow(string? file)
    {
        Theme.Apply(settings.Theme);
        SmoothScroll.Enable();
        fields = new(this);
        FieldEditor.SetCurrent(this, fields);
        InitializeComponent();
        AboutName.Text = Edition.Name;
        SetupWords();
        SetupTouchpad();
        SetupTools();
        SetupCommands();
        SetupKeys();
        IconStyleOptions.ItemsSource = AppIcons.Options;
        Icon = AppIcons.Find(settings.AppIcon).Image;
        IconStyleOptions.SelectedItem = AppIcons.Find(settings.AppIcon);
        Loc.Instance.Language = settings.Language;
        PropertyChangedEventHandler languageChanged = (_, _) => { LabelWindow(); ShowKeys(); };
        Loc.Instance.PropertyChanged += languageChanged;
        Theme.Changed += ThemeChanged;
        ScreenFit.Attach(this);
        SetupBars();
        SetupTopBar();
        SetupLists();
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
            InspectorCard.Prepare();
        };
        Surface.Paint += Paint;
        Surface.SizeChanged += (_, _) => { if (fitted) Fit(); };
        PreviewKeyDown += KeyPressed;
        PreviewKeyUp += KeyReleased;
        Deactivated += (_, _) => { LetHandGo(); ShowAlt(ModifierKeys.None); };
        // Another window took the mouse mid-drag: the drag ends where it is, as one step; other gestures are dropped
        Surface.LostMouseCapture += (_, _) => { EndTool(commit: tool?.CommitOnLostCapture == true); EndPan(); Surface.Invalidate(); };
        Closed += (_, _) =>
        {
            StopCamera();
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
        LabelLists();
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
        set { StopCamera(); camera = value; fitted = false; Surface.Invalidate(); }
    }

    private void ThemeChanged()
    {
        TintFrame();
        foreach (var window in sideWindows) TintFrame(window);
        Surface.Invalidate();
    }

    // Windows draws the frame's line and the system menu in the theme's tone. On systems without this attribute the call fails quietly.
    private void TintFrame() => TintFrame(this);
    private static void TintFrame(Window window)
    {
        int dark = Theme.IsLight ? 0 : 1;
        _ = DwmSetWindowAttribute(new System.Windows.Interop.WindowInteropHelper(window).Handle, 20, ref dark, sizeof(int));  // DWMWA_USE_IMMERSIVE_DARK_MODE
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
            if (session.Selected.Count == 1) InspectorCard.ShowCodeOf(moved);
            UpdateStatus();
            Surface.Invalidate();
            return;
        }
        updating = true;
        fields.DropForeign();
        DesignMode.IsChecked = session.Mode == EditorMode.Design;
        LogicMode.IsChecked = session.Mode == EditorMode.Logic;
        TryButton.Content = Loc.T(session.Trying ? "Stop" : "Try");
        if (sidesTrying != session.Trying) PlaceSides();

        PanelButton.ToolTip = session.Blank ? Loc.T("NoPanel") : session.Document.SpecialName is { } special
            ? Loc.Format("PanelButtonTipSpecial", PanelModel, session.Size.Width, session.Size.Height, special) : Loc.Format("PanelButtonTip", PanelModel, session.Size.Width, session.Size.Height);
        ShowRows(ScreenRows, screenList.Rows(), ScreenIcon);
        ShowLayerRows();
        SeePickedRow();
        ShowListHeads();
        ShowFoundLayers();

        ShowInspector();
        ShowPresets();
        DesignMode.IsEnabled = LogicMode.IsEnabled = TryButton.IsEnabled = !session.Blank;
        foreach (var one in ToolCatalog.All) toolButtons[one.Name].IsEnabled = !session.Blank || CanTake(one);
        NewScreenButton.IsEnabled = PanelButton.IsEnabled = session.CanEdit;
        LayerSearchButton.IsEnabled = commands["FindLayers"].Can;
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

    // The right card. Its place, its size and the canvas tool's touch panels are the window's, the properties its own element's.
    private void ShowInspector()
    {
        InspectorCard.Update(PresetsShown, ArrangingSections);
        ShowFilling(sectionFilling);
    }

    public InspectorPanel InspectorPanel => InspectorCard;  // for the tests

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
        if (LayerRows.IsMouseOver && !RowDragging) hover = (Mouse.DirectlyOver as FrameworkElement)?.DataContext is SideRow row && LayerUnder(row) is { } key && session.Layer(key) is not null ? key : null;
    }

    private void StateShown()
    {
        InspectorCard.MarkShownState();
        Surface.Invalidate();
    }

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
        pointsNear = near is { } at && HandlesNear(at);
        CanvasRenderer.Draw(canvas, session, camera, tool, settings.HoverOutline ? hover : null, settings.DottedGrid, hoverLink,
            near is { } mouse ? new((float)mouse.X, (float)mouse.Y) : null, Outlines);
        looseTool?.DrawOver(canvas, camera);
    }

    // Corners that grow toward the mouse, or the handles of an even row under it: its next move changes the picture
    private bool HandlesNear(Point at) => FramePoints.Near(session, camera, at.X, at.Y) || SmartHandles.Near(session, camera, at.X, at.Y);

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
        KeyClickSwitch.IsChecked = settings.KeyByClick;
        NotesSwitch.IsChecked = settings.ToolNotes;
        ReopenSwitch.IsChecked = settings.ReopenLast;
        NumbersSwitch.IsChecked = settings.LayerNumbers;
        NumbersRow.Visibility = ControlBar.EditedNumber is null ? Visibility.Collapsed : Visibility.Visible;  // none to show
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

    // Settings, About and What's new: over the editor, which waits
    private void ShowLayer(Grid layer, System.Windows.Media.ScaleTransform scale, bool show)
    {
        layer.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        EditorArea.Effect = show ? new System.Windows.Media.Effects.BlurEffect { Radius = 12 } : null;
        HoldSideWindows(show);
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

    // Not by Click: a screen reader turns a switch without one (05-137)
    private void SettingToggled(object sender, RoutedEventArgs e)
    {
        if (updating) return;
        settings.DottedGrid = GridSwitch.IsChecked == true;
        settings.HoverOutline = HoverSwitch.IsChecked == true;
        settings.KeyByClick = KeyClickSwitch.IsChecked == true;
        settings.ToolNotes = NotesSwitch.IsChecked == true;
        settings.ReopenLast = ReopenSwitch.IsChecked == true;
        settings.LayerNumbers = layerList.Numbers = NumbersSwitch.IsChecked == true;
        settings.Save();
        ShowLayerRows();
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
        StopCamera();
        camera = SceneLayout.Fit(session, Surface.ActualWidth, Surface.ActualHeight, Covered());
        fitted = true;
        ShowZoom();
        Surface.Invalidate();
    }

    // ---------- Modes and Try ----------

    private (Camera View, bool Fitted)? beforeTry;

    private void SetMode(EditorMode mode)
    {
        fields.Finish();  // what is being typed is applied first, by a key too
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
        StopCamera();
        camera = new Camera(scale, cx - (page.X + session.Size.Width / 2.0) * scale,
            cy - (page.Y + session.Size.Height / 2.0) * scale);
        ShowZoom();
        fitted = false;
        Surface.Invalidate();
    }

    private void ToggleTry()
    {
        fields.Finish();
        if (session.Trying)
        {
            session.StopTry();
            if (beforeTry is { } previous)
            {
                StopCamera();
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
            FinishZoom();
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
            bool Available(ControlEvent trigger, LinkAction action) => graph.FindEquivalentLink(link.Source, trigger, action, link.Target, key) is null;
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
        if (Gesture && key is Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LeftCtrl or Key.RightCtrl)
        {
            ChangeModifiers(modifiers);
            e.Handled = true;
            return;
        }
        if (key is Key.LeftAlt or Key.RightAlt) ShowAlt(modifiers);
        // A panel is being dragged: the keys wait until it is let go
        if (sideDrag is not null) { e.Handled = true; return; }
        if (RowDragging) { e.Handled = EditKey(key, modifiers); return; }
        if (PaletteOpen) { e.Handled = PaletteKey(key, modifiers); return; }
        // Tab and Enter go to its links
        if (AboutOpen) { if (key == Key.Escape) { ShowAbout(false); e.Handled = true; } return; }
        // The other keys scroll it
        if (WhatsNewOpen) { if (key == Key.Escape) { ShowWhatsNew(false); e.Handled = true; } return; }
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
        if (EditKey(key, modifiers, e.IsRepeat)) { e.Handled = true; return; }
        if (key == Key.F10 && modifiers == ModifierKeys.None) { OpenMenu(); e.Handled = true; return; }
        if (WelcomeOpen) { if (key == Key.Escape && canResume) { CloseWelcome(); e.Handled = true; } return; }
        if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase || modifiers != ModifierKeys.None) return;
        if (ToolKey(e.Key, down: true, e.IsRepeat)) { e.Handled = true; return; }
        if (e.Key != Key.Escape) return;
        if (session.Trying) ToggleTry();
        else if (LayerSearchOpen && session.Selection is null) ShowLayerSearch(false);
        else if (session.ClearMarks()) Surface.Invalidate();  // the row stays selected, as leaving it in Figma
        else session.Select(null);
        e.Handled = true;
    }

    private void KeyReleased(object sender, KeyEventArgs e)
    {
        ChangeModifiers(Keyboard.Modifiers);
        if ((e.Key == Key.System ? e.SystemKey : e.Key) is Key.LeftAlt or Key.RightAlt)
        {
            ShowAlt(Keyboard.Modifiers);
            // Held for the canvas, Alt does not open the window's own menu, which would take the next key
            if (pointer is not null) e.Handled = true;
        }
        if ((choice.HandHeld || (!SettingsOpen && !AboutOpen && !WhatsNewOpen && !WelcomeOpen)) && ToolKey(e.Key, down: false)) e.Handled = true;
    }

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
        words.Finish();  // the click that leaves the words does its own work too
        var press = CanvasInput.Press(session, camera, ActiveTool, at.X, at.Y, twice, modifiers.HasFlag(ModifierKeys.Shift), modifiers.HasFlag(ModifierKeys.Alt), modifiers.HasFlag(ModifierKeys.Control), Outlines, settings.KeyByClick);
        if (press.Canvas) { PressCanvas(at); return; }
        BeginTool(press.Tool);
        if (press.Tool is not null) heldFrom = at;
        if (press.Tool is MoveResizeTool { Copies: true }) Surface.Cursor = CopyCursor.Shown;
        if (press.Pan) StartPan(at);
        clickedFrom = press.Pan && ActiveTool == ToolChoice.Move ? at : null;
        if (press.FocusScreen) FocusScreen();
        if (press.Text is { } text) EditText(text, at);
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
        var under = ShowCursor(at, Keyboard.Modifiers);
        if (under.Layer != hover || under.Link != hoverLink || pointsNear || HandlesNear(at))
        {
            (hover, hoverLink) = (under.Layer, under.Link);
            Surface.Invalidate();
        }
    }

    // The cursor says what a press would do here
    private HoverResult ShowCursor(Point at, ModifierKeys modifiers)
    {
        var under = CanvasInput.Hover(session, camera, at.X, at.Y, Outlines, modifiers.HasFlag(ModifierKeys.Alt));
        Surface.Cursor = under.Link is not null ? Cursors.Hand : under.Copies ? CopyCursor.Shown : SmartCursor(under.Smart) ?? GripCursor(under.Grip);
        return under;
    }

    // Alt went down or up over the canvas, the mouse standing still. A gesture keeps its cursor: whether it copies was
    // settled by the press. Public for the tests, which have no keyboard.
    public void ShowAlt(ModifierKeys modifiers)
    {
        if (pointer is { } at && tool is null && panFrom is null && !session.Trying && ActiveTool == ToolChoice.Move) ShowCursor(at, modifiers);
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
        if (e.ChangedButton == MouseButton.Right && CanvasMenu(e.GetPosition(Surface)) is { } menu) menu.IsOpen = true;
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
        StopZoom();  // a gesture measures by the scale it began at
        tool = next;
        if (next.ScrollsAtEdge) CompositionTarget.Rendering += EdgeFrame;
        if (next.PulledLink is not null) hoverLink = null;  // the arrow has left the place it was found at
        Surface.CaptureMouse();
        Surface.Invalidate();
    }

    // The name of X, Y, W or H is pressed (05-104). The canvas takes the mouse, as for its own gestures: Esc, Shift and the
    // values in both panels go the same way. Let go without a move the field is typed into. Public for the tests.
    public void PullField(string field, TextBox box, Point at)
    {
        if (tool is not null || FieldDragTool.Start(session, field, at.X) is not { } pull) return;
        BeginTool(pull);
        pulled = box;
        Mouse.OverrideCursor = Cursors.SizeWE;
    }

    private TextBox? pulled;

    // The only way out of a gesture: a release, Esc, a lost mouse, Try, another mode or document.
    private void EndTool(bool commit, bool released = false)
    {
        if (tool is not { } ended) return;
        tool = null;  // first: what it commits refreshes the window
        if (ended is FieldDragTool) (pulled, Mouse.OverrideCursor) = (null, null);
        if (ended.ScrollsAtEdge) CompositionTarget.Rendering -= EdgeFrame;
        (heldFrom, heldAt, lastEdgeFrame) = (null, null, null);
        try
        {
            Action complete = released ? ended.Release : ended.Commit;
            if (ended is MoveResizeTool move) EndMove(move, commit, complete);
            else if (commit) complete();
            else if (ended is SmartGapTool or SmartSizeTool or FieldDragTool && session is { Selection: { } key, SelectionBounds: { } bounds }) UpdateGeometryInspector(key, bounds);
        }
        finally
        {
            ended.Dispose();
            Surface.ReleaseMouseCapture();
            Surface.Invalidate();
            if (ended is MoveResizeTool { Copies: true }) ShowAlt(Keyboard.Modifiers);  // Alt may be up by now
        }
    }

    // A tool can request returning to Move when the user completes or cancels its gesture.
    private void FinishTool(bool commit)
    {
        bool returnToMove = tool?.ReturnToMoveOnFinish == true;
        var canvas = tool as DrawCanvasTool;
        var (held, loose, at) = (tool, commit ? tool?.LooseEnds ?? [] : [], heldAt);
        var click = heldAt ?? heldFrom;
        EndTool(commit, released: commit);
        if (loose.Count > 0 && at is { } end) AskTarget(held!, loose, end);
        if (canvas is not null && commit) CanvasDrawn(canvas.Made);
        if (returnToMove) ChooseTool(ToolChoice.Move);
        // A text just made waits for its words, one that was clicked is edited (05-118)
        if (commit && held?.Typed is { } typed) EditText(typed.Key, typed.AtClick ? click : null);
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
            zoom.Shift(at.X - from.X, at.Y - from.Y);
            panFrom = at;
            fitted = false;
            return;
        }
        if (tool is not null) heldAt = at;
        ShowGesture(tool?.ControlChanged(camera, modifiers.HasFlag(ModifierKeys.Control)));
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

    // Shift, Alt or Ctrl during a gesture, the mouse standing still. Public for the tests, which have no keyboard.
    public void ChangeModifiers(ModifierKeys modifiers)
    {
        ShowGesture(tool?.ControlChanged(camera, modifiers.HasFlag(ModifierKeys.Control)));
        ShowGesture(tool?.ModifiersChanged(camera, modifiers.HasFlag(ModifierKeys.Shift), modifiers.HasFlag(ModifierKeys.Alt)));
    }

    private void ShowGesture(bool? changed)
    {
        if (changed != true) return;
        if (tool is MoveResizeTool or SmartGapTool or SmartSizeTool or FieldDragTool && tool.Preview is { } preview && session.Selection is { } key) UpdateGeometryInspector(key, preview.Rect);
        Surface.Invalidate();
    }

    private void UpdateGeometryInspector(string key, PixelRect rect)
    {
        ControlStrip.ShowGeometry(rect, SelectedRects);
        if (session.Selection == key) InspectorCard.ShowGeometry(rect, tool?.Preview is null ? null : SelectedRects());
    }

    // Where the selected layers stand now, in a gesture too
    private IReadOnlyList<PixelRect> SelectedRects() => [.. tool?.Preview?.Rects().Values ?? session.SelectedLayers.Select(layer => layer.Rect)];

    public void EndDrag() => EndTool(commit: true);

    public void Release()
    {
        if (panFrom is null)
        {
            var typed = tool is FieldDragTool { Preview: null } ? pulled : null;
            FinishTool(commit: true);
            typed?.Focus();
        }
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

    private static Cursor? SmartCursor(SmartHandle? handle) => handle is not { } held ? null
        : held.Axis switch { LayerAxis.Horizontal => Cursors.SizeWE, LayerAxis.Vertical => Cursors.SizeNS, _ => Cursors.Hand };

    private static Cursor? GripCursor(Grip grip) => grip switch
    {
        Grip.Left | Grip.Top or Grip.Right | Grip.Bottom => Cursors.SizeNWSE,
        Grip.Right | Grip.Top or Grip.Left | Grip.Bottom => Cursors.SizeNESW,
        Grip.Left or Grip.Right => Cursors.SizeWE,
        Grip.Top or Grip.Bottom => Cursors.SizeNS,
        _ => null
    };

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

    private void FitClick(object sender, RoutedEventArgs e) => Fit();

    // "Press → Audio", "Press → show Volume", "Release → hide Volume"
    public static string Describe(BehaviorStep step) => $"{step.Event} → " + step.Action switch
    {
        LinkAction.Navigate => step.Target,
        LinkAction.ShowPopup => Loc.Format("Show", step.Target),
        _ => Loc.Format("Hide", step.Target)
    };

    // ---------- The left card ----------

    private System.Windows.Media.Geometry ScreenIcon(string kind) => Glyph(PanelItems.IconOfScreen(kind));

    private System.Windows.Media.Geometry Glyph(string key) => (System.Windows.Media.Geometry)FindResource(key);

    private System.Windows.Media.Geometry KindIcon(string kind) =>
        Glyph(PanelItems.IconOfKind(kind));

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
        if ((sender as FrameworkElement)?.DataContext is not SideRow row) return;
        if (row.Key is { } key) PickLayer(key, Keyboard.Modifiers);
        else if (row.Row.Group is { } group) PickGroup(group, Keyboard.Modifiers);
    }

    // A row under the mouse frames its layer on the canvas, as in Figma (05-066)
    private void LayerRowEnter(object sender, MouseEventArgs e)
    {
        if (RowDragging || (sender as FrameworkElement)?.DataContext is not SideRow row || LayerUnder(row) is not { } key) return;
        (hover, hoverLink) = (key, null);
        Surface.Invalidate();
    }

    private void LayerRowLeave(object sender, MouseEventArgs e)
    {
        if (hover is null) return;
        hover = null;
        Surface.Invalidate();
    }

    // The head of a group frames all of it: the canvas frames the group of a layer
    private string? LayerUnder(SideRow row) => row.Key ?? layerList.LayersOf(row.Row).LastOrDefault();

    public void PickGroup(string group, ModifierKeys modifiers)
    {
        layerList.PickGroup(group, modifiers.HasFlag(ModifierKeys.Shift), modifiers.HasFlag(ModifierKeys.Control));
        ShowLayerRows();  // in Logic it only folds
    }

    public void PickLayer(string key, ModifierKeys modifiers) =>
        layerList.Pick(key, modifiers.HasFlag(ModifierKeys.Shift), modifiers.HasFlag(ModifierKeys.Control));

}
