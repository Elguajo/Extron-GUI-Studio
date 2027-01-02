using System.Windows.Controls;
using System.Windows.Input;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;
using SkiaSharp;

// 05-008, step 8: each control kind as the canvas draws it and as the window offers it
internal static partial class Program
{
    static void CheckControlKinds()
    {
        foreach (var kind in ControlCatalog.All)
        {
            var session = new EditorSession(Document.Create("landscape", "Room"));
            var rect = new PixelRect(100, 100, kind.Width, kind.Height);
            session.AddLayer(kind.Key, rect);
            byte[] Picture()
            {
                using var bitmap = new SKBitmap(1280, 800);
                using var canvas = new SKCanvas(bitmap);
                session.Select(null);
                CanvasRenderer.Draw(canvas, session, new Camera(1, 0, 0), null);
                return bitmap.GetPixelSpan().ToArray();
            }
            var design = Picture();
            session.StartTry();
            var still = Picture();
            session.TryPress(rect.X + 10, rect.Y + 10);
            var held = Picture();
            session.TryMove(rect.X + rect.Width - 10, rect.Y + 10);
            var moved = Picture();
            session.TryRelease();
            var left = Picture();
            session.StopTry();
            var back = Picture();
            session.StartTry();
            var again = Picture();
            // The first run starts from the same picture; a held button and a moved slider show at once
            Check(!held.SequenceEqual(still) == (kind.HasStates || kind.SetsValue) && !moved.SequenceEqual(held) == kind.SetsValue &&
                left.SequenceEqual(kind.SetsValue ? moved : still) && back.SequenceEqual(design) && again.SequenceEqual(still),
                $"{kind.Key}: the picture follows the finger in Try and is as before after it");
        }

        // A new or edited control looks at once as it does after undo or opening the file: the canvas passed over the
        // whole numbers the editor itself writes, so a new text was 14 instead of 24 (found by hand on 20.12.2026)
        foreach (var kind in ControlCatalog.All)
        {
            var added = Document.Create("landscape", "Room").AddLayer("page-1", kind.Key, new PixelRect(100, 100, 300, 120));
            static byte[] Look(Document document)
            {
                using var bitmap = new SKBitmap(1280, 800);
                using var canvas = new SKCanvas(bitmap);
                CanvasRenderer.Draw(canvas, new EditorSession(document), new Camera(1, 0, 0), null);
                return bitmap.GetPixelSpan().ToArray();
            }
            static string Card(Document document) => string.Join("; ", Inspector.Design(new EditorSession(document).Screens[0].Layers[0])
                .Select(section => $"{section.Title} {section.Rows.Count}"));
            bool Settled(Document document) => Document.Read(document.Serialize()) is var read &&
                Look(document).SequenceEqual(Look(read)) && Card(document) == Card(read);
            var wrong = new List<string>();
            if (!Settled(added.Document)) wrong.Add("new");
            var stroked = kind.Key == "shape" ? added.Document.WithProperty(added.Key, "native.strokeColor", "#FF0000") : added.Document;
            foreach (string path in kind.Properties.Where(rule => rule.Value is PropertyRule.NotNegative or PropertyRule.Positive).Select(rule => rule.Key))
            {
                if (path == "native.radius" && kind.Key == "button") continue;  // a button has no radius until GDL gives one
                if (!Settled(stroked.WithProperty(added.Key, path, "17"))) wrong.Add(path);
            }
            Check(wrong.Count == 0, $"{kind.Key}: a new or edited one looks as it does after the file is read {string.Join(", ", wrong)}".TrimEnd());
        }

        // A painter keeps the unchanged appearance through a move, then reads it again after a property edit.
        var dense = new EditorSession(LargeProject(3, 1000));
        var keys = dense.Screens[0].Layers.Select(layer => layer.Key).ToArray();
        dense.SelectMany(keys);
        static byte[] Frame(EditorSession session)
        {
            using var bitmap = new SKBitmap(960, 640);
            using var canvas = new SKCanvas(bitmap);
            canvas.Scale(1.35f);
            CanvasRenderer.Draw(canvas, session, new Camera(.5, 25, 25), null, frames: false);
            return bitmap.Bytes;
        }
        _ = Frame(dense);
        dense.Nudge(1, -1);
        bool movedFrame = Frame(dense).SequenceEqual(Frame(new EditorSession(Document.Read(dense.Document.Serialize()))));
        string shape = dense.Screens[0].Layers.First(layer => layer.Kind == "shape").Key;
        string slider = dense.Screens[0].Layers.First(layer => layer.Kind == "slider").Key;
        dense.EditProperty(shape, "fillColor", "#A1B2C3");
        dense.Select(slider);
        dense.TurnSelection(LayerTurn.Right);
        Check(movedFrame && Frame(dense).SequenceEqual(Frame(new EditorSession(Document.Read(dense.Document.Serialize())))),
            "dense canvas: cached appearance after nudge and property edits matches a freshly opened document at fractional scale");

        var slot = new InspectorSectionSlot();
        var position = new FieldPair("X", "10", "Y", "20");
        slot.Update(new("Position", [position]));
        var refreshed = slot.Update(new("Position", [new FieldPair("X", "30", "Y", "40")]));
        Check(ReferenceEquals(position, refreshed.Rows[0]) && position.LeftValue == "30" && position.RightValue == "40",
            "inspector: switching layers updates the visible position fields");
        var renamed = new FieldPair("X", "30", "Y", "40") { LeftTip = "A different property" };
        Check(ReferenceEquals(renamed, slot.Update(new("Position", [renamed])).Rows[0]),
            "inspector: different field metadata replaces the binding");

        var window = new EditorWindow();
        var layers = (ItemsControl)window.FindName("LayerRows");
        Check(ControlCatalog.All.All(kind => window.FindName(kind.Title + "Tool") is RadioButton { IsEnabled: true } && window.CommandOf("Add" + kind.Title).Can), "the bottom bar and the menu offer every control the catalog has");
        foreach (var (kind, name, key, icon) in new[]
        {
            ("button", "ButtonTool", Key.B, "IconButton"), ("label", "LabelTool", Key.T, "IconLabel"),
            ("shape", "ShapeTool", Key.R, "IconShape"), ("slider", "SliderTool", Key.S, "IconSlider")
        })
        {
            var tool = (RadioButton)window.FindName(name);
            bool chosen = window.ToolKey(key, down: true) && window.ActiveTool == kind && tool.IsChecked == true;
            string added = window.Session.AddLayer(kind, new PixelRect(20, 20, 60, 40));
            var row = layers.Items.Cast<SideRow>().Single(item => item.Key == added);
            Check(chosen && ReferenceEquals(tool.Tag, window.FindResource(icon)) && ReferenceEquals(row.Icon, tool.Tag),
                $"{kind}: {key} chooses its tool; the tool and the layer's row share one icon");
            window.Session.SetMode(EditorMode.Logic);
            Check(window.ActiveTool == "Move" && !window.ToolKey(key, down: true) && window.ActiveTool == "Move", $"{kind}: Logic puts the tool away and its key does nothing");
            window.Session.SetMode(EditorMode.Design);
        }
        window.Close();
    }
}
