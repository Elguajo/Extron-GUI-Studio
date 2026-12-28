using SkiaSharp;

namespace Editor.Canvas;

// One gesture on the canvas, from the press to the release. The window keeps at most one, passes it the pointer in view
// coordinates and ends it in one place. Commit or Release writes to the session; disposing alone cancels the gesture.
public interface ICanvasTool : IDisposable
{
    // False once the document, the mode or Try changed under the gesture: the window then cancels it.
    bool IsCurrent { get; }

    // Return true only when the canvas needs repainting.
    bool Update(Camera camera, double x, double y, bool shift, bool alt);

    // Shift or Alt went down or up while the mouse stands still
    bool ModifiersChanged(Camera camera, bool shift, bool alt) => false;

    // The same for Ctrl, said before each Update too. Few tools ask for it (05-106).
    bool ControlChanged(Camera camera, bool down) => false;

    void Commit();

    // A real pointer release can also settle a click. Losing capture normally drops the gesture.
    void Release() => Commit();
    bool CommitOnLostCapture => false;

    // Explicit finish (pointer release or Esc) can return a one-shot tool to Move.
    bool ReturnToMoveOnFinish => false;

    // What the gesture shows until it ends. The renderer reads it, the window only passes the tool on, so a new tool
    // brings its own preview without a change to the window (05-025).
    // Layers drawn where the gesture has taken them; the document still has them in the old place
    CanvasRenderer.DragPreview? Preview => null;
    // A link the tool draws itself, so the canvas leaves it out
    string? PulledLink => null;
    // Held at the edge of the field, the gesture scrolls it (05-082)
    bool ScrollsAtEdge => false;
    // Buttons whose arrow would end in the empty now: let go there, the window asks where it leads (05-084)
    IReadOnlyList<string> LooseEnds => [];
    // After the commit: the layer whose words are typed next, and whether from the place of the click or all anew (05-118)
    (string Key, bool AtClick)? Typed => null;
    // The hover and selection frames give way to what the tool draws
    bool HidesFrames => false;
    // Drawn last, over the finished canvas
    void DrawOver(SKCanvas canvas, Camera camera) { }
}
