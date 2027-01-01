using System.Windows;
using System.Windows.Input;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;
using SkiaSharp;

// 05-136: the key object by the mouse, the menus and the setting. What the commands do with it: CoreTests/KeyObjectTests.cs
internal static partial class Program
{
    static void CheckKeyObjectGestures()
    {
        const ModifierKeys none = ModifierKeys.None, alt = ModifierKeys.Alt, shift = ModifierKeys.Shift, ctrl = ModifierKeys.Control;
        var window = new EditorWindow { View = new Camera(1, 0, 0) };
        var w = window.Session;
        string untouched = w.Document.Serialize();
        // Off the middle, where a row has its handle
        Point On(string key) { var rect = w.RectOf(key); return new(rect.X + 24, rect.Y + 12); }
        void Click(string key, ModifierKeys modifiers = none) { window.Press(On(key), modifiers); if (window.Gesture) window.Release(); }
        string Now() => $"{string.Join(",", w.Selected.Order())} {w.KeyObject}".TrimEnd();
        void Pick(params string[] keys) { w.Select(null); w.SelectMany(keys); }

        // Alt+click, whatever the setting
        foreach (bool byClick in new[] { false, true })
        {
            string how = byClick ? "click sets it" : "click leaves one";
            w.Select(null);
            AppSettings.Current.KeyByClick = byClick;
            Click("mute");
            Check(Now() == "mute", $"key object ({how}): a click selects one");
            Click("mute", alt);
            Check(Now() == "mute" && !w.CanUndo, $"key object ({how}): Alt+click on the only one does nothing");
            Click("volume", shift);
            Click("mute", alt);
            Check(Now() == "mute,volume mute", $"key object ({how}): Alt+click on one of two");
            Click("volume", alt);
            Check(Now() == "mute,volume volume", $"key object ({how}): Alt+click on the other");
            Click("volume", alt);
            Check(Now() == "mute,volume", $"key object ({how}): Alt+click again releases it");
            Click("volume", alt);
            Click("volume", shift);
            Check(Now() == "mute", $"key object ({how}): Shift+click takes it out");
            Check(!w.CanUndo && w.Document.Serialize() == untouched, $"key object ({how}): no click is an edit");
        }

        // A plain click
        AppSettings.Current.KeyByClick = false;
        Pick("mute", "volume");
        Click("mute");
        Check(Now() == "mute", "key object: off, a click leaves the one under the mouse");
        AppSettings.Current.KeyByClick = true;
        Pick("mute", "volume");
        Click("mute");
        Check(Now() == "mute,volume mute", "key object: on, a click on a selected one sets it");
        Click("mute");
        Check(Now() == "mute,volume", "key object: on, the next click releases it");
        Click("mute", ctrl);
        Check(Now() == "mute", "key object: on, Ctrl+click still leaves one");
        Pick("mute", "volume");
        Click("title");
        Check(Now() == "title", "key object: on, a click on one not selected selects it");

        // A group: as long as it is all that is selected a click on it stays what it was
        w.SelectMany(["mute", "volume"]);
        w.GroupSelection();
        string grouped = w.Document.Serialize();
        w.Select(null);
        Click("mute");
        Click("mute");
        Check(Now() == "mute,volume", "key object: on, a click on the one group selected keeps it");
        Click("title", shift);
        Click("mute");
        Check(Now() == "mute,title,volume mute" && w.Document.Serialize() == grouped, "key object: on, with more selected a click in the group sets it");
        w.Undo();

        // A drag is still a drag
        AppSettings.Current.KeyByClick = false;
        Pick("mute", "volume");
        var (mute, volume) = (w.RectOf("mute"), w.RectOf("volume"));
        int before = w.Screen("home").Layers.Count;
        window.Press(On("mute"), alt);
        window.DragTo(On("mute") + new Vector(40, 150), alt);
        window.Release();
        Check(w.Screen("home").Layers.Count == before + 2 && w.RectOf("mute") == mute && w.KeyObject is null && w.Undo() && !w.CanUndo, "key object: Alt+drag still pulls out copies");
        AppSettings.Current.KeyByClick = true;
        Pick("mute", "volume");
        w.ToggleKeyObject("volume");
        window.Press(On("mute"), none);
        window.DragTo(On("mute") + new Vector(40, 150), alt);
        window.Release();
        Check(w.RectOf("volume") == volume with { X = volume.X + 40, Y = volume.Y + 150 } && Now() == "mute,volume volume" && w.Undo() && !w.CanUndo, "key object: a drag moves all of them and leaves it the key object");

        // The ring in the middle of a control in an even row
        Pick("title", "mute", "volume");
        w.TidySelection(TidyShape.Row);
        var ring = w.RectOf("mute");
        var middle = new Point(ring.X + ring.Width / 2, ring.Y + ring.Height / 2);
        Check(CanvasInput.Press(w, window.View, ToolChoice.Move, middle.X, middle.Y, false, false).Tool is SmartOrderTool, "key object: the ring of a row is where it was");
        window.Press(middle, alt);
        window.Release();
        Check(Now() == "mute,title,volume mute", "key object: Alt+click on the ring sets it too");

        // The bars of the row move to and from it
        var keys = w.SelectedLayers.OrderBy(layer => layer.X).Select(layer => layer.Key).ToList();
        if (w.KeyObject != keys[1]) w.ToggleKeyObject(keys[1]);
        double gap = w.SelectionGap(LayerAxis.Horizontal)!.Value;
        foreach (var (slot, pull, what) in new[] { (0, -6, "before it, pulled away"), (1, 6, "after it, pulled away") })
        {
            var places = keys.ToDictionary(key => key, w.RectOf);
            var bar = SmartHandles.At(w, window.View, places[keys[slot]].Right + gap / 2, places[keys[slot]].Y + places[keys[slot]].Height / 2);
            for (double y = places.Values.Min(rect => rect.Y); bar?.Axis is null && y < places.Values.Max(rect => rect.Bottom); y++)
                bar = SmartHandles.At(w, window.View, places[keys[slot]].Right + gap / 2, y);
            Check(bar is { Axis: LayerAxis.Horizontal }, $"key object: the bar {what}, is under the mouse");
            var tool = new SmartGapTool(w, bar!.Value, 0, 0);
            tool.Update(window.View, pull, 0, false, false);
            Check(tool.Gap == gap + 6, $"key object: the bar {what}, makes the gaps larger: {tool.Gap}");
            tool.Commit();
            Check(w.RectOf(keys[1]) == places[keys[1]] && w.RectOf(keys[0]).X == places[keys[0]].X - 6 && w.RectOf(keys[2]).X == places[keys[2]].X + 6 && w.Undo(),
                $"key object: the bar {what}, moves the others from it");
        }
        while (w.CanUndo) w.Undo();
        Check(w.Document.Serialize() == untouched, "key object: all of it can be undone");

        // The menus
        var line = window.CommandOf("KeyObject");
        Check(LinesOf(window).StartsWith("AddMenu | KeyObject AlignMenu", StringComparison.Ordinal), "key object menu: it stands before what goes by it");
        Pick("mute");
        Check(!line.Can && line.Text == "Make key object", "key object menu: one control has none");
        Pick("mute", "volume");
        line.Run();
        Check(Now() == "mute,volume volume" && line.Text == "Release key object", "key object menu: the main one of several");
        Click("mute", shift);
        Click("mute", shift);
        w.SelectMany(["title", "mute", "volume"], "mute");
        w.ToggleKeyObject("volume");
        Check(w.Selection == "mute" && line.Text == "Release key object", "key object menu: it releases the one there is");
        line.Run();
        Check(w.KeyObject is null, "key object menu: and there is none");
        Pick("mute", "volume");
        var menu = window.CanvasMenu(On("mute"))!;
        Check((string)MenuLine(menu, "KeyObject").Header == "Make key object", "key object: the right button offers it");
        ClickLine(MenuLine(menu, "KeyObject"));
        Check(Now() == "mute,volume mute", "key object: the right button sets the one under the mouse, not the main one");
        Check((string)MenuLine(window.CanvasMenu(On("volume"))!, "KeyObject").Header == "Make key object" && (string)MenuLine(window.CanvasMenu(On("mute"))!, "KeyObject").Header == "Release key object", "key object: its menu line says which way it goes");
        window.CommandOf("LogicCommand").Run();
        Check(!line.Can && w.KeyObject is null, "key object: none in Logic");
        window.CommandOf("DesignCommand").Run();

        // What is seen
        Pick("mute", "volume");
        SKColor[] Across()
        {
            using var bitmap = new SKBitmap(1400, 900);
            using (var canvas = new SKCanvas(bitmap)) CanvasRenderer.Draw(canvas, w, window.View, hover: null);
            return [.. Enumerable.Range((int)volume.Right - 5, 11).Select(x => bitmap.GetPixel(x, (int)volume.Y + 9))];
        }
        var usual = Across();
        w.ToggleKeyObject("mute");
        var left = Across();
        w.ToggleKeyObject("volume");
        var thick = Across();
        Check(usual.SequenceEqual(left) && !thick.SequenceEqual(usual), "key object: only its own frame is thick");

        AppSettings.Current.KeyByClick = false;
        window.Close();
    }
}
