using Extron.Studio.Canvas;
using Extron.Studio.Core;

internal static partial class Program
{
    static void CheckSelectionTool(EditorSession session, int offset)
    {
        var camera = new Camera(0.5, 40, 60);
        SelectionAction Press(double x, double y, bool twice = false) =>
            SelectionTool.Press(session, camera, 40 + x / 2, 60 + y / 2, twice);

        Check(Press(130, 230) == SelectionAction.Move && session.Selection == "open-audio",
            "Design selects the layer under the pointer before starting a move");
        Check(Press(1330, 230) == SelectionAction.Marquee && session.Selection == "open-audio",
            "a press in the gap starts the selection frame in Design and keeps the selection until release");
        session.SetMode(EditorMode.Logic);
        Check(Press(130, 230) == SelectionAction.None && session.Selection == "open-audio",
            "Logic selects without starting a move");
        Check(Press(1330, 230) == SelectionAction.Pan && session.Selection == "open-audio",
            "the gap pans in Logic without losing selection");
        Check(Press(130, 230, true) == SelectionAction.None && session.Mode == EditorMode.Design &&
            session.Selection == "open-audio", "Logic double click keeps the layer on return to Design");
        Check(Press(offset + session.Size.Width / 2, -56, true) == SelectionAction.FocusScreen &&
            session.ActiveScreen == "audio" && session.Selection is null,
            "double clicking the second title focuses its page at half zoom");
        Check(Press(2, 2, true) == SelectionAction.FocusScreen && session.ActiveScreen == "home",
            "double clicking empty page space focuses that page");
        session.StartTry();
        Check(Press(130, 230) == SelectionAction.None && session.Selection is null && !session.CanUndo,
            "Try ignores selection and selection changes leave history empty");
    }
}
