using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Extron.Studio.Core;
using Extron.Studio.Export;
using Extron.Studio.Windows;

internal static partial class Program
{
    static void CheckPanelActions(StudioDocument home)
    {
        var session = new EditorSession(home);
        foreach (string kind in new[] { "button", "label", "shape", "slider" })
        {
            var key = session.AddLayer(kind, new PixelRect(20, 400, 160, 60));
            Check(session.Selection == key && session.Layer(key)?.Kind == kind && session.Screen("home").Layers[^1].Key == key,
                $"add {kind} selects the new front layer");
        }
        var newLayers = session.Screen("home").Layers;
        Check(newLayers.Select(l => (int)l.Data["objectId"]!).Distinct().Count() == newLayers.Count &&
            newLayers.Where(l => l.Data["controlId"] is not null).Select(l => (int)l.Data["controlId"]!).Distinct().Count() == 4,
            "creation keeps unique Object IDs and Control IDs");
        NativeHomeExport.CreateFile(session.Document);
        Check(session.Document.Behavior is null, "new basic controls export through the independent Home generator");
        session.Select("mute");
        var rect = session.RectOf("mute");
        session.EditProperty("mute", "W", "200");
        session.EditProperty("mute", "name", "Silence");
        session.EditProperty("mute", "states.normal.text", "Quiet");
        session.EditProperty("mute", "states.normal.fill", "00AA55");
        var layer = session.Layer("mute")!;
        Check(layer.Width == 200 && layer.Name == "Silence" && layer.Data["states"]!["normal"]!["text"]!.GetValue<string>() == "Quiet" &&
            layer.Data["states"]!["normal"]!["fill"]!.GetValue<string>() == "#00AA55", "inspector writes dimensions, name, text and color to the document");
        Check(session.Undo() && session.Layer("mute")!.Data["states"]!["normal"]!["fill"]!.GetValue<string>() == "#284266" && session.Redo(),
            "inspector color is one undo/redo step");
        Reject(() => session.EditProperty("mute", "W", "0"), "inspector rejects zero width");
        Reject(() => session.EditProperty("mute", "controlId", "8102"), "inspector rejects duplicate Control ID");
        Reject(() => session.EditProperty("mute", "states.normal.fill", "bad color"), "inspector rejects invalid color");
        Check(session.RectOf("mute") == rect with { Width = 200 }, "invalid inspector changes keep geometry intact");
        session.DuplicateSelection();
        var copy = session.Selection!;
        session.ReorderSelection(true);
        Check(session.Screen("home").Layers.ToList().FindIndex(l => l.Key == copy) > session.Screen("home").Layers.ToList().FindIndex(l => l.Key == "volume"), "layer order changes through the session");
        session.DeleteSelection();
        Check(session.Layer(copy) is null && session.Undo() && session.Layer(copy) is not null, "delete and undo restore the copied layer");
        session.AddScreen(false);
        string page = session.ActiveScreen;
        session.EditProperty(page, "name", "Audio", screen: true);
        session.EditProperty(page, "background", "#335577", screen: true);
        session.AddScreen(true);
        string popup = session.ActiveScreen;
        Check(session.Screen(page).Name == "Audio" && session.Screen(page).Background == "#335577" && session.Screen(popup).Kind == ScreenKind.Popup, "screen creation promotes Home and edits the new page");
        session.ShowScreen("home");
        session.SetMode(EditorMode.Logic);
        session.CreateLink("mute", page);
        string link = session.Document.Behavior!.Links.Single().Key;
        session.EditLink(link, ControlEvent.Release);
        session.StartTry();
        session.TryPress(rect.X + 5, rect.Y + 5);
        Check(session.TryPage == "home", "edited release action waits for release");
        session.TryRelease();
        Check(session.TryPage == page, "new Logic link navigates in Try");
        session.StopTry();
        session.EditLink(link, null);
        Check(session.Document.Behavior!.Links.Count == 0 && session.Undo() && session.Document.Behavior!.Links.Count == 1, "delete link and undo");

        var window = new EditorWindow();
        foreach (var (name, key) in new[] { ("ButtonTool", Key.B), ("LabelTool", Key.T), ("ShapeTool", Key.R), ("SliderTool", Key.S) })
        {
            var tool = (RadioButton)window.FindName(name);
            Check(tool.IsEnabled && window.ToolKey(key, true) && tool.IsChecked == true, $"{name} is enabled and selected by its shortcut");
        }
        Check(window.PlacementRect("button", new Point(100, 200), new Point(35, 90), false) == new PixelRect(35, 90, 65, 110), "creation drag supports reverse direction in whole panel pixels");
        Check(window.PlacementRect("slider", new Point(1279, 799), new Point(1279, 799), true) == new PixelRect(1040, 760, 240, 40), "click placement near the edge stays inside the panel");
        window.Session.SetMode(EditorMode.Logic);
        Check(window.ActiveTool == "Move" && window.ToolKey(Key.L, true) && ((RadioButton)window.FindName("LinkTool")).IsChecked == true, "Logic switches from creation to the Link tool");
        window.Session.SetMode(EditorMode.Design);
        Check(window.ActiveTool == "Move" && ((Button)window.FindName("ControlsTile")).IsEnabled && ((Button)window.FindName("NewScreenButton")).IsEnabled, "Design activates the left catalog and new-screen command");
        window.Session.Select("mute");
        Check(window.InspectorSections.SelectMany(s => s.Rows).OfType<FieldPair>().Any(f => f.LeftProperty == "X" && f.RightProperty == "Y") &&
            window.InspectorSections.SelectMany(s => s.Rows).OfType<ColorRow>().Any(r => r.First.Property == "states.normal.fill"), "inspector supplies editable geometry and state colors");
        window.Close();
    }
}
