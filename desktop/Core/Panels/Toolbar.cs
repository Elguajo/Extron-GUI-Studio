namespace Extron.Studio.Core.Panels;

// What stands on the vertical toolbar (05-046), as in Illustrator: the user fills it and takes tools off. An item is a group
// of tools (one button, the rest under it) or "command:" with the name of a tool from a group. The other commands of the
// menu are not tools and do not stand here.
public static class Toolbar
{
    public static readonly IReadOnlyList<(string Group, IReadOnlyList<string> Commands)> Tools =
    [
        ("GroupAlignX", ["AlignLeft", "AlignHorizontalCenter", "AlignRight"]),
        ("GroupAlignY", ["AlignTop", "AlignVerticalCenter", "AlignBottom"]),
        ("GroupSpace", ["SpaceHorizontal", "SpaceVertical"]),
        ("GroupOrder", ["BringToFront", "BringForward", "SendBackward", "SendToBack"])
    ];

    // Also what it holds until the user changes it
    public static readonly IReadOnlyList<string> Groups = [.. Tools.Select(tool => tool.Group)];

    // Everything that may stand on it
    public static readonly IReadOnlyList<string> All = [.. Groups, .. Tools.SelectMany(tool => tool.Commands).Select(command => ControlBar.CommandPrefix + command)];

    // The user's items, null: the usual ones. What is not a tool is passed over, a repeated one stands once.
    public static IReadOnlyList<string> Items(IReadOnlyList<string>? saved) => saved is null ? Groups : [.. saved.Where(All.Contains).Distinct()];
}
