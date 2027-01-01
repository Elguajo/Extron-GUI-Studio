using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Editor.Canvas;

namespace Editor.Windows;

// Two fingers move the field, a pinch zooms it, a mouse's wheel zooms as before (05-135). Windows tells them apart,
// or WheelTurn where it does not.
public partial class EditorWindow
{
    private const int SidewaysWheel = 0x020E;  // WM_MOUSEHWHEEL, which WPF leaves out
    private readonly WheelTurn turns = new();
    private (Camera Camera, int Delta) notch;  // the view before the last one of a wheel

    public string? Hovered => hover;  // for the tests

    private void SetupTouchpad()
    {
        Touchpad.Tell();
        SourceInitialized += (_, _) => ((HwndSource)PresentationSource.FromVisual(this)!).AddHook(SidewaysMessage);
    }

    private nint SidewaysMessage(nint window, int message, nint wide, nint data, ref bool handled)
    {
        // Over a panel or a window of the editor the canvas under it stays
        if (message != SidewaysWheel || !Surface.IsMouseOver && !wordsLayer.IsMouseOver) return 0;
        Sideways((short)((long)wide >> 16), GetMessageTime(), Mouse.GetPosition(Surface), Touchpad.Sent());
        handled = true;
        return 0;
    }

    private void SurfaceWheel(object sender, MouseWheelEventArgs e) => Turn(e.Delta, Keyboard.Modifiers, e.Timestamp, e.GetPosition(Surface), Touchpad.Sent());

    // touchpad: what Windows says of the sender, null when it does not. Public with Sideways for the tests, which have none
    public void Turn(int delta, ModifierKeys modifiers, int time, Point at, bool? touchpad = null)
    {
        // A pinch comes with Ctrl
        if (modifiers.HasFlag(ModifierKeys.Control)) turns.Forget();
        else if (touchpad ?? turns.Fingers(delta, time))
        {
            if (touchpad is null && turns.Mistook) TakeBackNotch(at);
            MoveField(new Vector(0, delta), at);
            return;
        }
        else notch = (camera, delta);
        Wheel(delta, at);
    }

    // The fingers go sideways, or the wheel is tilted: there is nothing else it could mean
    public void Sideways(int delta, int time, Point at, bool? touchpad = null)
    {
        if (touchpad is null)
        {
            turns.Fingers(delta, time, sideways: true);
            if (turns.Mistook) TakeBackNotch(at);
        }
        MoveField(new Vector(-delta, 0), at);
    }

    // The first part of a stroke may happen to be a whole notch, and the zoom has set off
    private void TakeBackNotch(Point at)
    {
        StopZoom();
        camera = notch.Camera;
        ShowZoom();
        MoveField(new Vector(0, notch.Delta), at);
    }

    // At once: the fingers themselves are smooth, and Windows lets the field run on after them
    private void MoveField(Vector delta, Point at)
    {
        // A layer, a frame or a value held by the mouse is measured from where it was pressed: the field waits
        if (tool is { ScrollsAtEdge: false }) return;
        var by = delta * (WheelTurn.Reach / WheelTurn.Notch);
        fitted = false;
        if (panTarget is { } target) panTarget = target + by;
        zoom.Shift(by.X, by.Y);
        MoveCamera(new Point(camera.X, camera.Y) + by);
        // The mouse stands still and something else has come under it
        if (panFrom is null && !words.Typing) MoveTo(at);
    }

    [DllImport("user32.dll")] private static extern int GetMessageTime();
}
