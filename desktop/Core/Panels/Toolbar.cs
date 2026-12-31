namespace Editor.Core.Panels;

// What stands on the vertical toolbar (05-046), as in Illustrator: the user fills it and takes tools off. An item is a group
// of tools (one button, the rest under it) or "command:" with the name of a tool from a group. The other commands of the
// menu are not tools and do not stand here.
public static class Toolbar
{
    public static readonly IReadOnlyList<(string Group, IReadOnlyList<string> Commands)> Tools =
    [
        ("GroupSize", ["SameSize", "SameWidth", "SameHeight"]),
        ("GroupTidy", ["TidyRow", "TidyColumn", "TidyGrid"]),
        ("GroupTurn", ["RotateRight", "FlipHorizontal", "FlipVertical"]),
        ("GroupLook", ["CopyLook", "PasteLook"]),
        ("GroupOrder", ["BringToFront", "BringForward", "SendBackward", "SendToBack"]),
        ("GroupAlignX", ["AlignLeft", "AlignHorizontalCenter", "AlignRight"]),
        ("GroupAlignY", ["AlignTop", "AlignVerticalCenter", "AlignBottom"]),
        ("GroupSpace", ["SpaceHorizontal", "SpaceVertical"])
    ];

    // What it holds until the user changes it: what the Control Panel above does not show at once (05-058). Aligning and
    // the gaps stand there, here they are in the list. The two halves of the look are a click each, so they stand apart.
    public static readonly IReadOnlyList<string> Usual = ["GroupSize", "GroupTidy", ControlBar.CommandPrefix + "CopyLook", ControlBar.CommandPrefix + "PasteLook", "GroupOrder"];

    public static readonly IReadOnlyList<string> Groups = [.. Tools.Select(tool => tool.Group)];

    // Everything that may stand on it
    public static readonly IReadOnlyList<string> All = [.. Groups, .. Tools.SelectMany(tool => tool.Commands).Select(command => ControlBar.CommandPrefix + command)];

    // The user's items, null: the usual ones. What is not a tool is passed over, a repeated one stands once.
    public static IReadOnlyList<string> Items(IReadOnlyList<string>? saved) => saved is null ? Usual : [.. saved.Where(All.Contains).Distinct()];
}
