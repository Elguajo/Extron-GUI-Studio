using System.Windows;
using System.Windows.Input;

namespace Editor.Windows;

// Typing on the canvas (05-118): what opens it. CanvasText does the rest, FieldEditor ends it with its own fields.
public partial class EditorWindow
{
    private CanvasText words = null!;
    private System.Windows.Controls.Canvas wordsLayer = null!;
    public CanvasText Words => words;  // for the tests

    private void SetupWords()
    {
        // Right over the canvas and under the panels, which may cover a part of the words
        var layer = new System.Windows.Controls.Canvas { ClipToBounds = true };
        Workspace.Children.Insert(Workspace.Children.IndexOf(Surface) + 1, layer);
        wordsLayer = layer;
        words = new(layer, () => session, () => camera, () => Surface.Focus());
        fields.Words = words;
        // The wheel and its button move the view here too
        layer.PreviewMouseWheel += (_, e) => { SurfaceWheel(layer, e); e.Handled = true; };
        layer.PreviewMouseDown += (_, e) =>
        {
            if (e.ChangedButton != MouseButton.Middle) return;
            StartPan(e.GetPosition(Surface));
            e.Handled = true;
        };
    }

    // at: where the click was; null selects all the words
    private void EditText(string key, Point? at = null)
    {
        hover = hoverLink = null;
        words.Begin(key, at);
        Surface.Invalidate();
    }

    // Enter is the canvas's only while nothing else has the keyboard: a button or a row is pressed by it
    private bool CanvasHasKeys => !fields.Typing && (Keyboard.FocusedElement is null or EditorWindow || Surface.IsKeyboardFocusWithin);
}
