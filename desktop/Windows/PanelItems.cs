using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using Editor.Core.Model;
using Editor.Core.Panels;

namespace Editor.Windows;

// The picture and the name of what may stand on the Control Panel, the toolbar and the properties panel.
internal static class PanelItems
{
    // The pictures of a control's kind and of a screen, for the lists and the inspector's head
    public static string IconOfKind(string kind) => kind == "group" ? "IconGroupLayers" : "Icon" + (ControlCatalog.Find(kind)?.Title ?? "Unknown");
    public static string IconOfScreen(string kind) => kind switch
    {
        "start" => "IconHome",
        "popups" => "IconGroup",
        "popup" => "IconPopup",
        "special" => "IconSpecial",
        _ => "IconPage"
    };

    // The pictures that are not called after their item
    private static readonly Dictionary<string, string> IconNames = new()
    {
        ["DuplicateAction"] = "Copy", ["EditText"] = "Label", ["UnlockAll"] = "Unlocked", ["ShowAll"] = "Shown", ["DottedGrid"] = "Dots", ["MakeStartPage"] = "Home", ["StartScreen"] = "Home", ["CustomizeBar"] = "Customize", ["CustomizeTools"] = "Customize", ["CustomizeSections"] = "Customize", ["RenameWorkspace"] = "RenameLayer", ["DeleteWorkspace"] = "DeleteAction",
        ["kinds"] = "SelectAll", ["similar"] = "SelectSimilar", ["fill"] = "Colors", ["text"] = "Label", ["font"] = "FontSize", ["radius"] = "Radius", ["range"] = "Range",
        ["align"] = "AlignLeft", ["toscreen"] = "ScreenHorizontalCenter", ["gap"] = "GapX", ["same"] = "SameWidth", ["geometry"] = "Geometry", ["order"] = "BringToFront",
        ["behavior"] = "Logic", ["connect"] = "Link", ["map"] = "ArrangeScreens", ["id"] = "Ids", ["ids"] = "Ids"
    };

    // "ExportCommand" has IconExport, "AddButton" the tool's own. Public for the tests: every item has one.
    public static string IconOf(string item)
    {
        string id = ControlBar.CommandOf(item) ?? (Group(item) is { } group ? group[0] : item);
        if (id == ProjectSetup.Current.Special?.Id) return "IconSpecial";
        if (IconNames.TryGetValue(id, out var name)) return "Icon" + name;
        if (id.EndsWith("Command", StringComparison.Ordinal)) id = id[..^"Command".Length];
        return "Icon" + (id.StartsWith("Add", StringComparison.Ordinal) ? id[3..] : id);
    }

    public static string LabelOf(string id, IReadOnlyDictionary<string, Command> commands) => ControlBar.CommandOf(id) is { } command ? commands[command].Text
        : Loc.T(Group(id) is not null ? id : PanelSections.All.Contains(id) ? id + "Head" : "Bar." + id);

    private static IReadOnlyList<string>? Group(string id) => Toolbar.Tools.FirstOrDefault(tool => tool.Group == id).Commands;

    // In the colour of the button around it
    public static Path Icon(FrameworkElement from, string icon)
    {
        var path = new Path { Style = (Style)from.FindResource("Icon"), Data = (Geometry)from.FindResource(icon) };
        path.SetBinding(Shape.StrokeProperty, new Binding("Foreground") { RelativeSource = new(RelativeSourceMode.FindAncestor, typeof(Button), 1) });
        return path;
    }

    public static void Tell(FrameworkElement element, string tip)
    {
        element.ToolTip = tip;
        AutomationProperties.SetName(element, tip);
    }

    public static void Tell(FrameworkElement element, string name, string keys, string rest = "", bool teaches = false)
    {
        Tip.Set(element, name, keys, rest, teaches);
        AutomationProperties.SetName(element, (string)element.ToolTip);
    }
}
