using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;
using SkiaSharp;

// 05-118: the words of a control typed on the canvas, as in Figma. The rules of the document are checked in CoreTests.
internal static partial class Program
{
    static void CheckCanvasText()
    {
        const ModifierKeys none = ModifierKeys.None;
        string file = Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json");
        // Not shown: a gesture would take the real mouse, and a click become a drag
        var window = new EditorWindow(file);
        var session = window.Session;
        window.View = new Camera(1, 0, 0);
        const string button = "open-audio";
        var rect = session.RectOf(button);
        var middle = new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
        string before = session.Document.Serialize();
        TextBox Box() => window.Words.Box ?? throw new Exception("Nothing is being typed");
        void Click(Point at, bool twice = false) { window.Press(at, none, twice); if (window.Gesture) window.Release(); }
        void Twice(Point at) { Click(at); Click(at, twice: true); }
        bool Key(Key key) => window.Words.Key(key);

        Click(middle);
        Check(!window.Words.Typing && session.Selection == button, "canvas text: one click selects");
        Click(middle, twice: true);
        Check(window.Words.Typing && Box().Text == session.TextOf(button) && Box().SelectionLength == 0 && !window.Gesture && session.Document.Serialize() == before,
            "canvas text: a double click opens the words with the caret in them and holds no drag");
        Box().Text = "Sound";
        Check(session.Document.Serialize() == before, "canvas text: nothing is written while it is typed");
        Check(Key(System.Windows.Input.Key.Escape) && !window.Words.Typing && session.TextOf(button) == "Sound" && session.Selection == button, "canvas text: Esc keeps the words and the selection, as in Figma");
        Check(session.Undo() && !session.CanUndo && session.Document.Serialize() == before, "canvas text: what was typed is one step of undo");

        Keyboard.ClearFocus();  // a window of the checks before may still have it, and Enter is a focused button's
        Check(window.EditKey(System.Windows.Input.Key.Enter, none) && window.Words.Typing && Box().SelectedText == Box().Text && Box().Text.Length > 0, "canvas text: Enter opens the words of the selected control, all selected");
        Check(Key(System.Windows.Input.Key.Enter) && !window.Words.Typing && !session.CanUndo, "canvas text: Enter again closes them, unchanged words are no edit");
        Check(!window.EditKey(System.Windows.Input.Key.Enter, none, repeat: true) && !window.Words.Typing, "canvas text: Enter held down does not open them again");
        session.Select(null);
        Check(!window.EditKey(System.Windows.Input.Key.Enter, none) && !window.CommandOf("EditText").Can, "canvas text: with nothing selected Enter does nothing");

        Twice(middle);
        Box().Text = "Elsewhere";
        Click(new Point(900, 700));
        Check(!window.Words.Typing && session.TextOf(button) == "Elsewhere" && session.Selection is null && session.Undo() && !session.CanUndo, "canvas text: a click elsewhere keeps the words and does its own work");

        Twice(middle);
        Box().Text = "Lost";
        session.Undo();
        session.Select(null);
        Check(!window.Words.Typing && session.Document.Serialize() == before, "canvas text: the field goes when its layer is no longer the one selected");

        Twice(middle);
        Box().Text = "Logic";
        window.CommandOf("LogicCommand").Run();
        Check(!window.Words.Typing && session.Mode == EditorMode.Logic && session.Layer(button)!.Data["states"]!["normal"]!["text"]!.GetValue<string>() == "Logic", "canvas text: Logic takes the words typed so far");
        window.CommandOf("DesignCommand").Run();
        Check(session.Undo() && !session.CanUndo, "canvas text: one step");

        // The Label tool, as Figma's text tool
        var empty = new Point(900, 600);
        window.ToolKey(System.Windows.Input.Key.T, down: true);
        Click(empty);
        string label = session.Selection!;
        Check(window.Words.Typing && Box().SelectedText == "Label" && window.ActiveTool == ToolChoice.Move && session.Layer(label)!.Kind == "label", "canvas text: a new label waits for its words");
        Box().Text = "Hall";
        int layers = session.Screens[0].Layers.Count;
        window.CommandOf("AddLabel").Run();
        Click(new Point(empty.X + 20, empty.Y + 20));
        Check(window.Words.Typing && session.TextOf(label) == "Hall" && session.Selection == label && Box().SelectionLength == 0 && session.Screens[0].Layers.Count == layers, "canvas text: the tool on a label that is there edits it");
        Key(System.Windows.Input.Key.Escape);
        window.CommandOf("AddLabel").Run();
        window.Press(new Point(empty.X + 20, empty.Y + 20), none);
        window.DragTo(new Point(empty.X + 120, empty.Y + 60), none);
        window.Release();
        Check(window.Words.Typing && session.Selection != label && session.Screens[0].Layers.Count == layers + 1, "canvas text: a frame drawn over a label is a new one");
        Key(System.Windows.Input.Key.Escape);
        while (session.Undo()) { }

        // A group: the first double click takes the control out of it, the next one its words
        string other = session.AddLayer("shape", new PixelRect(700, 500, 60, 40));
        session.SelectMany([button, other]);
        window.CommandOf("GroupLayers").Run();
        session.Select(null);
        Twice(middle);
        bool inside = !window.Words.Typing && session.Selected.Count == 1;
        Twice(middle);
        Check(inside && window.Words.Typing, "canvas text: in a group the first double click takes the control, the second its words");
        window.Words.Finish();
        while (session.Undo()) { }
        window.Close();

        // The words stay where they were drawn, for every alignment and zoom
        foreach (string align in new[] { "top-left", "middle-center", "bottom-right" })
        {
            var raw = JsonNode.Parse(before)!;
            foreach (var one in raw["document"]!["pages"]![0]!["layers"]!.AsArray().Where(layer => layer!["key"]!.GetValue<string>() == button))
                foreach (var (_, state) in one!["states"]!.AsObject()) (state!["textAlign"], state["text"]) = (align, "Hamburg AVA To");
            string path = Path.Combine(Path.GetTempPath(), $"canvas-text-{Guid.NewGuid():N}.json");
            File.WriteAllText(path, raw.ToJsonString());
            var shown = new EditorWindow(path) { Left = -4000, Top = 0, Width = 1500, Height = 900, WindowStartupLocation = WindowStartupLocation.Manual, ShowActivated = false };
            shown.Show();
            foreach (double zoom in new[] { .35, 1, 3 })
            {
                shown.View = new Camera(zoom, 300 - rect.X * zoom, 300 - rect.Y * zoom);
                SKColor[] Drawn() => Pixels(canvas => CanvasRenderer.Draw(canvas, shown.Session, shown.View, null, frames: false));
                shown.Session.Select(button);
                var full = Drawn();
                shown.CommandOf("EditText").Run();
                var box = shown.Words.Box!;
                box.Select(0, 0);
                box.UpdateLayout();
                var bare = Drawn();
                var drawn = Ink((x, y) => Math.Abs(full[y * 1400 + x].Red - bare[y * 1400 + x].Red) > 40);
                var field = (FrameworkElement)box.Parent;
                var picture = new RenderTargetBitmap(1400, 800, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                picture.Render(field);
                var bytes = new byte[1400 * 800 * 4];
                picture.CopyPixels(bytes, 1400 * 4, 0);
                var typed = Ink((x, y) => bytes[(y * 1400 + x) * 4 + 3] > 40);
                Check(Math.Abs(drawn.Left - typed.Left) <= 2 && Math.Abs(drawn.Right - typed.Right) <= 2 && Math.Abs(drawn.Top - typed.Top) <= 2 && Math.Abs(drawn.Bottom - typed.Bottom) <= 2,
                    $"canvas text: {align} at {zoom:0.##} stays in place ({drawn} and {typed})");
                shown.Words.Finish();
                if (zoom < 1) continue;
                // The caret goes between the letters that were clicked
                double third = typed.Left + typed.Width / 3;
                shown.Press(new Point(third, typed.Top + typed.Height / 2), ModifierKeys.None, twice: true);
                box = shown.Words.Box!;
                double caret = box.TranslatePoint(box.GetRectFromCharacterIndex(box.CaretIndex).TopLeft, shown.Surface).X;
                Check(box.CaretIndex > 0 && box.CaretIndex < box.Text.Length && Math.Abs(caret - third) <= 14 * zoom, $"canvas text: {align} at {zoom:0.##}, the caret is where the click was");
                shown.Words.Finish();
            }
            shown.Close();
            File.Delete(path);
        }

        static SKColor[] Pixels(Action<SKCanvas> paint)
        {
            using var image = new SKBitmap(1400, 800);
            using (var canvas = new SKCanvas(image)) paint(canvas);
            return image.Pixels;
        }
        static Rect Ink(Func<int, int, bool> has)
        {
            var all = System.Windows.Rect.Empty;
            for (int y = 0; y < 800; y++)
                for (int x = 0; x < 1400; x++)
                    if (has(x, y)) all.Union(new Point(x, y));
            return all;
        }
    }
}
