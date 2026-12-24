using System.IO;
using System.Text.Json.Nodes;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
using Extron.Studio.Windows;

// 05-028: tools and properties are described in the catalogs; the window builds its bar, keys and card from them
internal static partial class Program
{
    static void CheckDescriptions()
    {
        // The lists themselves
        var tools = ToolCatalog.All;
        bool keysApart = new[] { EditorMode.Design, EditorMode.Logic }.All(mode =>
            tools.Where(tool => tool.In(mode)).Select(tool => tool.Shortcut).Distinct().Count() == tools.Count(tool => tool.In(mode)));
        Check(tools.Select(tool => tool.Name).Distinct().Count() == tools.Count && keysApart &&
            ControlCatalog.All.All(kind => tools.Count(tool => tool.Name == kind.Key && tool.Shortcut == kind.Shortcut) == 1),
            "tools: names differ, keys differ within a mode, every control has its tool");
        Check(tools.All(tool => Loc.Complete(tool.Title + "ToolTip")) && ControlCatalog.All.All(kind => Loc.Complete("Kind." + kind.Key)),
            "tools: every tool and control has its words in both languages");
        var fields = ControlCatalog.All.SelectMany(kind => kind.Card).SelectMany(section => section.Rows).SelectMany(row => new[] { row.First, row.Second }).OfType<PropertyField>();
        var words = ControlCatalog.All.SelectMany(kind => kind.Card).Select(section => section.Title + "Head")
            .Concat(fields.Where(field => field is { Label: not null, LabelFrom: null }).Select(field => field.Label + "Key"))
            .Concat(fields.Where(field => field.Tip is not null).Select(field => field.Tip + "Tip"));
        Check(words.Where(key => !Loc.Complete(key)).ToList() is { Count: 0 }, "properties: every section, field and tooltip has its words in both languages");

        // The bar shows the list, in its order
        var window = new EditorWindow();
        IEnumerable<RadioButton> Bar(string name) => ((StackPanel)window.FindName(name)).Children.Cast<RadioButton>();
        bool Follows(string name, EditorMode? mode) => Bar(name).Select(AutomationProperties.GetName).SequenceEqual(tools.Where(tool => tool.Mode == mode).Select(tool => tool.Title)) &&
            Bar(name).All(button => ReferenceEquals(button, window.FindName(button.Name)) && button.Tag is not null && (string)button.ToolTip == Loc.Format(AutomationProperties.GetName(button) + "ToolTip", $" ({tools.Single(tool => tool.Title == AutomationProperties.GetName(button)).Shortcut})"));
        Check(Follows("CommonTools", null) && Follows("DesignTools", EditorMode.Design) && Follows("LogicTools", EditorMode.Logic), "the bar has the described tools in their order");
        var missed = new List<string>();
        foreach (var mode in new[] { EditorMode.Design, EditorMode.Logic })
        {
            window.Session.SetMode(mode);
            foreach (var tool in tools)
            {
                window.ToolKey(Key.V, down: true);
                bool took = window.ToolKey(Enum.Parse<Key>(tool.Shortcut.ToString()), down: true);
                if (took != tool.In(mode) || window.ActiveTool != (took ? tool.Name : ToolChoice.Move)) missed.Add($"{mode} {tool.Name}");
            }
        }
        Check(missed.Count == 0, $"each tool's key works in its modes only {string.Join(", ", missed)}".TrimEnd());
        window.Close();

        // What may be edited is on the card of a new control, but for the fields it leaves out and those marked hidden
        foreach (var kind in ControlCatalog.All)
        {
            var session = new EditorSession(StudioDocument.Create("tlp-pro-1025m", "Room"));
            var layer = session.Layer(session.AddLayer(kind.Key, new PixelRect(10, 10, kind.Width, kind.Height)))!;
            var data = (JsonObject)layer.Data.DeepClone();
            if (data["native"] is not JsonObject) data["native"] = new JsonObject();
            data["native"]!["radius"] ??= 4;
            if (kind.Key == "shape") { data["native"]!["thickness"] = 2; data["native"]!["strokeColor"] ??= "#112233"; }
            var shown = Inspector.Design(layer with { Data = data }).SelectMany(section => section.Rows).SelectMany(row => row switch
            {
                FieldPair pair => new[] { pair.LeftProperty, pair.RightProperty },
                ColorRow colors => [colors.First.Property, colors.Second?.Property],
                _ => []
            }).ToHashSet();
            var absent = kind.Properties.Keys.Where(path => !shown.Contains(path)).ToList();
            Check(absent.SequenceEqual(kind.Key == "slider" ? ["native.radius"] : Array.Empty<string>()), $"{kind.Key}: the card has every editable property {string.Join(", ", absent)}".TrimEnd());
        }

        // A property no control has yet: the description alone gives the card its row and tells what may be edited
        var card = new PropertySection[]
        {
            new("Appearance", new PropertyRow(new("native.padding", "Size", PropertyRule.NotNegative) { Default = "3" },
                new("native.glow", "Weight", PropertyRule.NotNegative) { Default = "0", Optional = true })),
            new("Stroke", new PropertyRow(new("native.glowColor", "Level", PropertyRule.Color))) { Needs = "native.glow" }
        };
        var trial = new ControlKind("gauge", 10, 10, card) { Shortcut = 'G' };
        string Rows(string json) => string.Join("; ", Inspector.Sections(trial.Card, (JsonObject)JsonNode.Parse(json)!).SelectMany(section => section.Rows).Select(row => row switch
        {
            FieldPair pair => $"{pair.LeftValue} {pair.LeftProperty} {pair.RightValue} {pair.RightProperty}".TrimEnd(),
            ColorRow colors => $"{colors.First.Hex} {colors.First.Property}",
            _ => "?"
        }));
        Check(Rows("""{"native":{"padding":7,"glow":2,"glowColor":"#102030"}}""") == "7 native.padding 2 native.glow; 102030 native.glowColor" &&
            Rows("""{"native":{"glow":0,"glowColor":"#102030"}}""") == "3 native.padding 0 native.glow" && Rows("{}") == "3 native.padding 0" &&
            trial.Properties.Count == 3 && trial.Title == "Gauge", "a new property needs only its description: the row, its usual value and its rule");
    }
}
