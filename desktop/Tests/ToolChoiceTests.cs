using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;

// 05-027: the chosen tool, Hand and the Hand that Space holds, first without a window
internal static partial class Program
{
    static void CheckToolChoice()
    {
        string sample = Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json");
        var session = new EditorSession(StudioDocument.Read(File.ReadAllText(sample)));
        var choice = new ToolChoice();
        Check(choice.Active(session) == "Move" && !choice.Draws && choice.Fits(EditorMode.Design) && choice.Fits(EditorMode.Logic), "Move is the first tool and stays in both modes");
        choice.Choose("shape");
        choice.HoldHand(true);
        Check(choice.Active(session) == "Hand" && choice.Chosen == "shape" && choice.Draws, "Space holds the hand over the chosen tool");
        choice.Choose("label");
        Check(choice.Active(session) == "Hand", "a tool chosen while Space is down waits for its release");
        choice.HoldHand(false);
        Check(choice.Active(session) == "label", "Space released: the chosen tool is back");
        Check(choice.Fits(EditorMode.Design) && !choice.Fits(EditorMode.Logic), "a control's tool belongs to Design");
        choice.Choose(ToolChoice.Link);
        Check(!choice.Fits(EditorMode.Design) && choice.Fits(EditorMode.Logic) && choice.Draws, "Link belongs to Logic");
        choice.Choose(ToolChoice.Hand);
        session.StartTry();
        Check(!choice.Draws && choice.Fits(EditorMode.Design) && choice.Fits(EditorMode.Logic) && choice.Active(session) == "Move", "Hand stays in both modes; in Try the mouse is a finger");
        session.StopTry();
        var button = session.RectOf("open-audio");
        var press = CanvasInput.Press(session, new Camera(1, 0, 0), choice.Active(session), button.X + 5, button.Y + 5, twice: false, shift: false);
        Check(press == new PressResult(Pan: true) && session.Selection is null, "Hand: a press on a layer moves the view and selects nothing");

        // The same through the window's own mouse events
        var window = new EditorWindow(sample);
        var w = window.Session;
        var surface = (FrameworkElement)window.FindName("Surface");
        var mouse = Mouse.GetPosition(surface);
        window.View = new Camera(1, mouse.X - button.X - 20, mouse.Y - button.Y - 20);
        void Mouses(RoutedEvent e) => surface.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = e });
        string before = w.Document.Serialize();
        window.ToolKey(Key.Space, down: true);
        Mouses(Mouse.MouseDownEvent);
        Check(surface.Cursor == Cursors.SizeAll && !window.Gesture && w.Selection is null, "Space held: a press on a layer takes the view, not the layer");
        window.ToolKey(Key.Space, down: false);
        Mouses(Mouse.MouseUpEvent);
        Mouses(Mouse.MouseDownEvent);
        Check(surface.Cursor is null && window.Dragging && w.Selection == "open-audio", "Space released: the same press takes the layer");
        Mouses(Mouse.MouseUpEvent);
        window.ToolKey(Key.R, down: true);
        w.SetMode(EditorMode.Logic);
        bool moveInLogic = window.ActiveTool == "Move" && ((RadioButton)window.FindName("MoveTool")).IsChecked == true;
        window.ToolKey(Key.H, down: true);
        w.SetMode(EditorMode.Design);
        Check(moveInLogic && window.ActiveTool == "Hand" && ((RadioButton)window.FindName("HandTool")).IsChecked == true && w.Document.Serialize() == before,
            "another mode puts a drawing tool away and keeps Hand, the bar shows the same");

        // 05-029: Space let go where the tool keys are off (Try, Settings) left the hand over the chosen tool
        using var source = new HwndSource(0, 0, 0, 0, 0, "keys", IntPtr.Zero);
        bool SpaceUp()
        {
            var up = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Space) { RoutedEvent = Keyboard.PreviewKeyUpEvent };
            window.RaiseEvent(up);
            return up.Handled;
        }
        window.ToolKey(Key.V, down: true);
        window.ToolKey(Key.Space, down: true);
        w.StartTry();
        w.StopTry();
        Check(window.ActiveTool == "Hand", "Space held through Try: the hand is still there after it");
        w.StartTry();
        SpaceUp();
        w.StopTry();
        Check(window.ActiveTool == "Move" && surface.Cursor is null, "Space let go in Try: no hand after it");
        window.ToolKey(Key.Space, down: true);
        window.ShowSettings(true);
        SpaceUp();
        window.ShowSettings(false);
        Check(window.ActiveTool == "Move" && surface.Cursor is null, "Space let go in Settings: no hand after them");
        w.StartTry();
        bool inTry = SpaceUp();
        w.StopTry();
        window.ShowSettings(true);
        bool inSettings = SpaceUp();
        window.ShowSettings(false);
        Check(!inTry && !inSettings, "without the hand Space goes to the focused button there");
        window.Close();
    }
}
