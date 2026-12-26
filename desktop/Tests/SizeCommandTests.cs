using Extron.Studio.Core;
using Extron.Studio.Windows;

// 05-058, 05-096: Size and Tidy up in the window. The operations are checked in CoreTests/ControlBarTests.cs.
internal static partial class Program
{
    static void CheckSizeCommands()
    {
        var window = new EditorWindow();
        var w = window.Session;
        string[] two = ["mute", "volume"], sizes = ["SameWidth", "SameHeight", "SameSize"], tidy = ["TidyRow", "TidyColumn", "TidyGrid"];
        Check(LinesOf(window, "GroupSize") == string.Join(" ", sizes) && LinesOf(window, "GroupTidy") == string.Join(" ", tidy), "size and tidy menus: three commands each");
        CheckLine(window, "size menu", "SameWidth", two, (d, keys) => d.MatchLayers(keys, keys[0], LayerAxis.Horizontal));
        CheckLine(window, "size menu", "SameHeight", two, (d, keys) => d.MatchLayers(keys, keys[0], LayerAxis.Vertical));
        CheckLine(window, "size menu", "SameSize", two, (d, keys) => d.MatchLayers(keys, keys[0], null));
        foreach (var shape in Enum.GetValues<TidyShape>()) CheckLine(window, "tidy menu", "Tidy" + shape, two, (d, keys) => d.TidyLayers(keys, shape));

        w.Select("mute");
        Check(!sizes.Concat(tidy).Any(id => window.CommandOf(id).Can), "size and tidy menus: one layer has nothing to match");
        w.SelectMany(["card", "volume", "title"]);
        Check(!window.CommandOf("TidyRow").Can && sizes.All(id => window.CommandOf(id).Can), "tidy menu: no row wider than the screen, the sizes still work");
        w.Lock(["volume"], true);
        w.SelectMany(two);
        Check(!sizes.Concat(tidy).Any(id => window.CommandOf(id).Can) && w.Undo(), "size and tidy menus: a locked layer stops them");
        CheckAway(window, "size and tidy menus", two, [.. sizes, .. tidy]);
        window.Close();
    }
}
