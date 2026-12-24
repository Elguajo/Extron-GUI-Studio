using Extron.Studio.Core;

namespace Extron.Studio.Canvas;

public delegate ICanvasTool? BeginGesture(EditorSession session, Camera camera, double x, double y);

// A tool of the bottom bar (05-028). Name is what ToolChoice keeps, a control's kind for the tools that make one. Title
// names the button for a screen reader; the window finds its icon (Icon<Title>) and tooltip (<Title>ToolTip) by it.
public sealed record CanvasToolInfo(string Name, string Title, char Shortcut)
{
    // The mode whose bar has it, null for both
    public EditorMode? Mode { get; init; }
    // The gesture a press begins; null for Move, Hand and Canvas, whose presses CanvasInput reads itself
    public BeginGesture? Begin { get; init; }

    public bool In(EditorMode mode) => Mode is null || Mode == mode;
}

// Every tool, in the bar's order: a new one is an entry here with its gesture, an icon and its words. The window builds
// its buttons, keys and modes from the list. The controls' tools come from ControlCatalog.
public static class ToolCatalog
{
    public static readonly IReadOnlyList<CanvasToolInfo> All =
    [
        new(ToolChoice.Move, "Move", 'V'),
        new(ToolChoice.Hand, "Hand", 'H'),
        // Figma's Frame: the panel is chosen in the right card, a press adds a page of it
        new(ToolChoice.Canvas, "Canvas", 'F') { Mode = EditorMode.Design },
        .. ControlCatalog.All.Select(kind => new CanvasToolInfo(kind.Key, kind.Title, kind.Shortcut)
        {
            Mode = EditorMode.Design, Begin = (session, camera, x, y) => CreateControlTool.Begin(session, camera, kind.Key, x, y)
        }),
        new(ToolChoice.Link, "Link", 'L') { Mode = EditorMode.Logic, Begin = DrawLinkTool.Begin }
    ];

    public static CanvasToolInfo Get(string name) => All.FirstOrDefault(tool => tool.Name == name) ??
        throw new InvalidOperationException($"Unknown tool '{name}'.");

    public static CanvasToolInfo? ForKey(char letter, EditorMode mode) => All.FirstOrDefault(tool => tool.Shortcut == letter && tool.In(mode));
}
