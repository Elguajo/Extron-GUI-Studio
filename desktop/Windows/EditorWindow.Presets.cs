using System.Windows;
using System.Windows.Controls;
using Extron.Studio.Canvas;
using Extron.Studio.Core;

namespace Extron.Studio.Windows;

// A touch panel in the canvas tool's list. Icon* is its outline to scale in a 20 x 20 square.
public sealed record PanelPreset(string Profile, string Name, string Size, double IconWidth, double IconHeight, bool Current, bool Can, string Tip);

// The canvas tool (05-054), as Figma's Frame: a new project is an empty canvas, and the right panel offers the touch
// panels. One click gives the canvas its panel and first page, a drag on the field draws one of any size. All pages of a
// project have one size, as in a GDL file, so later the tool adds pages of that size. A drawn canvas may still be given a
// touch panel; a touch panel stays.
public partial class EditorWindow
{
    // An empty canvas always offers them: there is nothing else to show there
    public bool PresetsShown => session.Blank || (session.CanEdit && choice.Chosen == ToolChoice.Canvas);
    public IReadOnlyList<PanelPreset> Presets => PresetRows.ItemsSource as IReadOnlyList<PanelPreset> ?? [];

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
        if (shown && openField is not null) Surface.Focus();  // what is being typed is applied before its field goes
        PresetPanel.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        InspectorCard.Visibility = inspector.Shown && !shown ? Visibility.Visible : Visibility.Collapsed;
        if (!shown) return;
        bool own = !session.Blank && session.Document.Profile is null;
        PresetNote.Text = Loc.T(session.Blank ? "PanelOrDrawNote" : own ? "OwnSizeNote" : "OnePanelNote");
        PanelPreset[] rows = [.. StudioDocument.Profiles.Select(panel =>
        {
            bool current = !session.Blank && panel.Key == session.Document.Profile, can = session.Blank || own || current;
            return Outline(panel.Key, panel.Value, current, can, Loc.T(session.Blank ? "PresetTip" : own ? "PresetOwnTip" : can ? "PresetPageTip" : "PresetOtherTip") + (can ? "" : commands["NewCommand"].Hint));
        })];
        if (!rows.SequenceEqual(Presets)) PresetRows.ItemsSource = rows;
    }

    private static PanelPreset Outline(string profile, PanelSize size, bool current, bool can, string tip)
    {
        double scale = 18.0 / Math.Max(size.Width, size.Height);
        return new(profile, PanelName(profile), Measure(size), size.Width * scale, size.Height * scale, current, can, tip);
    }

    private void PresetClick(object sender, RoutedEventArgs e) => TakePreset(((PanelPreset)((FrameworkElement)sender).DataContext).Profile);

    // Public for the tests
    public void TakePreset(string profile)
    {
        if (session.Blank)
        {
            session.ChoosePanel(profile, Loc.T("Untitled"));
            Fit();
        }
        else if (!session.CanEdit) return;
        else if (session.Document.Profile is null)
        {
            session.SetPanel(profile);
            if (fitted) Fit();
        }
        else if (profile == session.Document.Profile) AddScreen(false);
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
