using Extron.Studio.Core;
using SkiaSharp;

namespace Extron.Studio.Canvas;

// One gesture on the canvas, from the press to the release. The window keeps at most one, passes it the pointer in view
// coordinates and ends it in one place. Commit or Release writes to the session; disposing alone cancels the gesture.
public interface ICanvasTool : IDisposable
{
    // False once the document, the mode or Try changed under the gesture: the window then cancels it.
    bool IsCurrent { get; }

    // Return true only when the canvas needs repainting.
    bool Update(Camera camera, double x, double y, bool shift, bool alt);

    void Commit();

    // A real pointer release can also settle a click. Losing capture normally drops the gesture.
    void Release() => Commit();
    bool CommitOnLostCapture => false;

    // Explicit finish (pointer release or Esc) can return a one-shot tool to Move.
    bool ReturnToMoveOnFinish => false;

    // What the gesture shows over the finished canvas
    void DrawOver(SKCanvas canvas, Camera camera) { }
}
