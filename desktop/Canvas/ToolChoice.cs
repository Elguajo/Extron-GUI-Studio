using Extron.Studio.Core;

namespace Extron.Studio.Canvas;

// The tool the bottom bar has chosen, by its name in ToolCatalog; and the Hand that Space holds over
// it for a moment, as in Figma (05-027). Which tool the mouse has follows from both, so no tool needs a flag of its own.
public sealed class ToolChoice
{
    public const string Move = "Move", Hand = "Hand", Canvas = "Canvas", Link = "Link";

    public string Chosen { get; private set; } = Move;
    public bool HandHeld { get; private set; }

    // A tool that draws is put away by Esc, and by the mode it does not belong to
    public bool Draws => Chosen == Canvas || ToolCatalog.Get(Chosen).Begin is not null;
    public bool Fits(EditorMode mode) => ToolCatalog.Get(Chosen).In(mode);

    // What the mouse does now. Try's mouse is a finger: the choice waits until Try ends.
    public string Active(EditorSession session) => session.Trying ? Move : HandHeld ? Hand : Chosen;

    // Space held stays held: the hand goes over whatever is chosen
    public void Choose(string tool) => Chosen = tool;
    public void HoldHand(bool down) => HandHeld = down;
}
