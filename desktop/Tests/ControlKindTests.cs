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
            var session = new EditorSession(StudioDocument.Create("landscape", "Room"));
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
            var added = StudioDocument.Create("landscape", "Room").AddLayer("page-1", kind.Key, new PixelRect(100, 100, 300, 120));
            static byte[] Look(StudioDocument document)
            {
                using var bitmap = new SKBitmap(1280, 800);
                using var canvas = new SKCanvas(bitmap);
                CanvasRenderer.Draw(canvas, new EditorSession(document), new Camera(1, 0, 0), null);
                return bitmap.GetPixelSpan().ToArray();
            }
            static string Card(StudioDocument document) => string.Join("; ", Inspector.Design(new EditorSession(document).Screens[0].Layers[0])
                .Select(section => $"{section.Title} {section.Rows.Count}"));
            bool Settled(StudioDocument document) => StudioDocument.Read(document.Serialize()) is var read &&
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
