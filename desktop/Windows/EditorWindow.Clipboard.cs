using System.IO;
using Extron.Studio.Canvas;
using Extron.Studio.Core;

namespace Extron.Studio.Windows;

// Cut, copy and paste of layers (05-075). What is pasted where is EditorSession's to say.
public partial class EditorWindow
{
    // The tests put their own here and leave the user's clipboard alone
    public ILayerClipboard LayerClipboard { get; set; } = new WindowsLayerClipboard();

    private void CopyLayers()
    {
        if (!LayerClipboard.Write(session.CopySelection().Write())) Say(Loc.T("CopyFailed"));
    }

    // Layers the clipboard did not take stay where they are
    private void CutLayers()
    {
        try { session.CutSelection(clip => { if (!LayerClipboard.Write(clip.Write())) throw new IOException(); }); }
        catch (IOException) { Say(Loc.T("CopyFailed")); }
    }

    private void PasteLayers(Action<LayerClip> paste)
    {
        if (LayerClip.Read(LayerClipboard.Read()) is not { } clip) { Say(Loc.T("CopyFailed")); return; }
        try { paste(clip); }
        // Nothing was changed: no number is left in 1–65535, or the record is not one this project can hold
        catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or OverflowException) { Warn(ex.Message); }
    }

    // The middle of what is seen of the screen shown, in its pixels; null while it is out of sight
    private (double X, double Y)? SeenMiddle()
    {
        if (SceneLayout.Place(session).FirstOrDefault(place => place.Screen.Key == session.ActiveScreen) is not { } page) return null;
        var covered = Covered();
        var (left, top) = camera.ToWorld(covered.Left, covered.Top);
        var (right, bottom) = camera.ToWorld(Surface.ActualWidth - covered.Right, Surface.ActualHeight - covered.Bottom);
        (left, right) = (Math.Max(left - page.X, 0), Math.Min(right - page.X, session.Size.Width));
        (top, bottom) = (Math.Max(top - page.Y, 0), Math.Min(bottom - page.Y, session.Size.Height));
        return right > left && bottom > top ? ((left + right) / 2, (top + bottom) / 2) : null;
    }
}
