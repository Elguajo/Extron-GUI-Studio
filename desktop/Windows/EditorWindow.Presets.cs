using System.Windows;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;

namespace Editor.Windows;

// A touch panel in the canvas tool's list. Icon* is its outline to scale in a 20 x 20 square.
public sealed record CanvasPreset(string Key, string Name, string Size, double IconWidth, double IconHeight, bool Current, bool Can, string Tip)
{
    public override string ToString() => Name;  // said by a screen reader instead of the record's dump
}

// The canvas tool (05-054), as Figma's Frame: a new project is an empty canvas, and the right panel offers the touch
// panels. One click gives the canvas its panel and first page, a drag on the field draws one of any size. All pages of a
// project have one size, as in a GDL file, so later the tool adds pages of that size. A drawn canvas may still be given a
// touch panel; a touch panel stays.
public partial class EditorWindow
{
    // An empty canvas always offers them: there is nothing else to show there
    public bool PresetsShown => session.Blank || (session.CanEdit && choice.Chosen == ToolChoice.Canvas);
    public IReadOnlyList<CanvasPreset> Presets => PresetRows.ItemsSource as IReadOnlyList<CanvasPreset> ?? [];

    // The plus and Ctrl+N: no question and no file yet
    public void NewCanvas()
    {
        if (tab is { File: null } && session.Blank) { if (WelcomeOpen) CloseWelcome(); }  // it is there already
        else Attach(new ProjectTab(EditorSession.Empty(), FreeNumber()));
        TakeTool(ToolChoice.Canvas);
    }

    private int FreeNumber()
    {
        var taken = Projects.Where(one => one.File is null).Select(one => one.Number).ToHashSet();
        return Enumerable.Range(1, int.MaxValue - 1).First(n => !taken.Contains(n));
    }

    private void ShowPresets()
    {
        if (session is null) return;
        bool shown = PresetsShown;
        if (shown) fields.Finish();  // what is being typed is applied before its field goes
        PresetPanel.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        InspectorCard.Visibility = inspector.Shown && !shown ? Visibility.Visible : Visibility.Collapsed;
        if (!shown) return;
        bool own = !session.Blank && session.Document.Preset is null;
        PresetNote.Text = Loc.T(session.Blank ? "PanelOrDrawNote" : own ? "OwnSizeNote" : "OnePanelNote");
        CanvasPreset[] rows = [.. Edition.Presets.Select(panel =>
        {
            bool current = !session.Blank && panel.Key == Edition.PresetOf(session.Document), can = session.Blank || own || current;
            return Outline(panel.Key, panel.Size, current, can, Loc.T(session.Blank ? "PresetTip" : current ? "PresetPageTip" : own ? "PresetOwnTip" : "PresetOtherTip") + (can ? "" : commands["NewCommand"].Hint));
        })];
        if (!rows.SequenceEqual(Presets)) PresetRows.ItemsSource = rows;
    }

    private static CanvasPreset Outline(string preset, CanvasSize size, bool current, bool can, string tip)
    {
        double scale = 18.0 / Math.Max(size.Width, size.Height);
        return new(preset, Edition.PresetName(preset), Measure(size), size.Width * scale, size.Height * scale, current, can, tip);
    }

    private void PresetClick(object sender, RoutedEventArgs e) => TakePreset(((CanvasPreset)((FrameworkElement)sender).DataContext).Key);

    // Public for the tests
    public void TakePreset(string preset)
    {
        if (session.Blank)
        {
            if (Edition.Own(preset) is { } made) session.ChooseCanvas(made.Size, Loc.T("Untitled")); else session.ChoosePreset(preset, Loc.T("Untitled"));
            Fit();
        }
        else if (!session.CanEdit) return;
        else if (preset == Edition.PresetOf(session.Document)) AddScreen(false);
        else if (session.Document.Preset is null)
        {
            if (Edition.Own(preset) is { } own) session.SetCanvasSize(own.Size); else session.SetPreset(preset);
            if (fitted) Fit();
        }
        else return;
        ChooseTool(ToolChoice.Move);
        Surface.Focus();
    }

    // The field itself was pressed: the first canvas is drawn there, the next ones have its size and their own places
    private void PressCanvas(Point at)
    {
        if (session.Blank) { BeginTool(new DrawCanvasTool(session, camera, at.X, at.Y, Loc.T("Untitled"))); return; }
        AddScreen(false);
        ChooseTool(ToolChoice.Move);
    }

    // It stays where it was drawn, as in Figma. A click drew nothing, so the ways to a canvas are told.
    private void CanvasDrawn(PixelRect? made)
    {
        if (made is not { } rect) { ShowInspectorPanel(); Say(Loc.T("ChoosePanelNote")); return; }
        camera = camera with { X = camera.X + rect.X * camera.Scale, Y = camera.Y + rect.Y * camera.Scale };
        fitted = false;
        ShowZoom();
        ChooseTool(ToolChoice.Move);
        Surface.Invalidate();
    }
}
