using Extron.Studio.Core;

namespace Extron.Studio.Canvas;

// One pointer gesture: moves the selection, stretches it by its frame, or settles a selection click on release.
public sealed class MoveResizeTool : ICanvasTool
{
    public const double Threshold = 3;
    private readonly EditorSession session;
    private readonly IReadOnlyList<ScreenView> screens;
    private readonly Grip grip;
    private readonly SelectionAction pressAction;
    private readonly double fromX, fromY;
    private readonly IReadOnlyList<string> selection;
    private readonly HashSet<string> moving;
    private bool finished;

    public string Key { get; }
    public PixelRect Start { get; }
    public double LastX { get; private set; }
    public double LastY { get; private set; }
    public CanvasRenderer.DragPreview? Preview { get; private set; }

    public MoveResizeTool(EditorSession session, string key, Grip grip, double x, double y, SelectionAction pressAction = SelectionAction.None)
    {
        this.session = session;
        Key = key;
        this.grip = grip;
        this.pressAction = pressAction;
        fromX = LastX = x;
        fromY = LastY = y;
        // The held layer takes the rest of the selection along, moved or stretched.
        selection = session.Selected;
        moving = session.IsSelected(key) ? [.. selection] : [key];
        Start = moving.Count > 1 ? session.SelectionBounds!.Value : session.RectOf(key);
        screens = session.Screens;
    }

    public bool IsCurrent => !finished && session.CanEdit && session.Selection == Key &&
        selection.SequenceEqual(session.Selected) && ReferenceEquals(screens, session.Screens);

    // Return true only when the canvas or guides need repainting.
    public bool Update(Camera camera, double x, double y, bool shift, bool alt)
    {
        if (!IsCurrent) return false;
        LastX = x;
        LastY = y;
        double vx = x - fromX, vy = y - fromY;
        if (Preview is null && Math.Abs(vx) < Threshold && Math.Abs(vy) < Threshold) return false;
        var preview = Preview ??= new CanvasRenderer.DragPreview(session, moving);
        double dx = vx / camera.Scale, dy = vy / camera.Scale;
        var target = preview.Screen;
        bool gap = false, lockY = false;
        if (grip == Grip.None && session.Screens.Count > 1)
        {
            var hit = SceneLayout.Hit(session, camera, x, y);
            gap = hit is null;
            if (hit is { } spot && spot.Screen != preview.Screen)
            {
                target = spot.Screen;
                var pages = SceneLayout.Place(session);
                double offset = pages.First(p => p.Screen == preview.Screen).X - pages.First(p => p.Screen == target).X;
                if (shift) { dy = 0; shift = false; lockY = true; }
                dx += offset;
            }
        }
        var (rect, guides) = Snapping.Apply(Start, grip, dx, dy, camera.Scale, target, session.Size, moving, shift, alt || gap, lockY);
        if (preview.Rect == rect && preview.Target == target && preview.Guides == guides && preview.InGap == gap) return false;
        preview.Target = target;
        preview.InGap = gap;
        preview.Guides = guides;
        preview.Rect = rect;
        return true;
    }

    public bool ModifiersChanged(Camera camera, bool shift, bool alt) => Update(camera, LastX, LastY, shift, alt);

    public bool ChangesPage => Preview is { } p && p.Target != p.Screen;

    // A lost mouse keeps a real move where it is. Only a pointer release settles a pending selection click.
    public bool CommitOnLostCapture => true;

    public void Release()
    {
        if (!IsCurrent || Preview is not null)
        {
            Commit();
            return;
        }
        Dispose();
        if (pressAction == SelectionAction.MoveOrToggle) session.ToggleSelection(Key);
        else if (pressAction == SelectionAction.MoveOrSelect) session.Select(Key);
    }

    public void Commit()
    {
        if (!IsCurrent || Preview is not { InGap: false } preview)
        {
            Dispose();
            return;
        }
        finished = true;
        try
        {
            if (ChangesPage) session.TransferLayers(preview.Rects(), preview.Target.Key);
            else if (moving.Count > 1 && grip != Grip.None) session.ScaleSelection(preview.Rect);
            else session.SetRects(preview.Rects());
        }
        finally { Dispose(); }
    }

    public void Dispose()
    {
        finished = true;
        Preview?.Dispose();
        Preview = null;
    }
}
