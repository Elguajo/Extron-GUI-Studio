namespace Extron.Studio.Core.Panels;

// What stands on the vertical toolbar (05-046), as in Illustrator: the user fills it and takes tools off. An item is a group
// of commands (one button, the rest under it) or "command:" with a command's name, as on the Control Panel.
public static class Toolbar
{
    // Also what it holds until the user changes it
    public static readonly IReadOnlyList<string> Groups = ["GroupAlignX", "GroupAlignY", "GroupSpace", "GroupOrder"];

    // The user's items, null: the usual ones. A name this version does not know is passed over, a repeated one stands once.
    public static IReadOnlyList<string> Items(IReadOnlyList<string>? saved, Func<string, bool> commandExists) => saved is null ? Groups
        : [.. saved.Where(item => item is not null && (ControlBar.CommandOf(item) is { } command ? commandExists(command) : Groups.Contains(item))).Distinct()];
}
