using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Agent;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;

// Places and sizes to the hundredth of a pixel (docs/schema-4.ru.md). The mouse still puts layers on whole ones.
internal static partial class Program
{
    static void CheckFractions(Document home)
    {
        // Three layers of 10 between 0 and 41: the middle one at 15.5
        PixelRect[] three = [new(0, 0, 10, 10), new(12, 0, 10, 10), new(31, 0, 10, 10)];
        var even = LayerGeometry.Space(three, LayerAxis.Horizontal);
        Check(even.Select(rect => rect.X).SequenceEqual([0, 15.5, 31]) && LayerGeometry.Gap(even, LayerAxis.Horizontal) == 5.5, "fractions: 10, 10 and 10 between 0 and 41 leave gaps of 5.5");
        PixelRect[] thirds = [new(0, 0, 10, 10), new(9, 0, 10, 10), new(20, 0, 10, 10), new(40, 0, 10, 10)];
        var shared = LayerGeometry.Space(thirds, LayerAxis.Horizontal);
        Check(LayerGeometry.Gap(shared, LayerAxis.Horizontal) == 3.33 && SmartLayout.Of(shared)?.Gap(LayerAxis.Horizontal) == 3.33, "fractions: gaps of a third are one gap, not three");
        Check(new PixelRect(0.1, 0, 0.2, 1).Right == 0.3 && new PixelRect(1, 1, 5, 5) with { X = 0.1 + 0.2 } == new PixelRect(0.3, 1, 5, 5), "fractions: sums keep to the hundredth");

        // The mouse: what it moves lands on whole pixels, what it leaves alone stays
        var part = new PixelRect(10.25, 20.5, 30.75, 40.5);
        Check(LayerGeometry.Move(part, 5.4, 0) == part with { X = 16 } && LayerGeometry.Move(part, 0, -3) == part with { Y = 18 }, "fractions: a move along one axis keeps the other");
        Check(LayerGeometry.Resize(part, Grip.Right, 9.6, 0) == part with { Width = 40 } && LayerGeometry.Resize(part, Grip.Top, 0, 4) == part with { Y = 24, Height = 37 }, "fractions: a side pulled keeps the opposite one");
        PixelRect[] pair = [new(0.5, 0.25, 10, 10), new(20.5, 5.75, 10, 10)];
        var frame = LayerGeometry.Bounds(pair)!.Value;
        Check(LayerGeometry.Scale(pair, frame with { Width = 60 }).Select(rect => (rect.Y, rect.Height)).SequenceEqual(pair.Select(rect => (rect.Y, rect.Height))) &&
            LayerGeometry.Bounds(LayerGeometry.Scale(pair, frame with { Width = 60 })) == frame with { Width = 60 } && LayerGeometry.Scale(pair, frame with { X = 3 })[1] == pair[1] with { X = 23 },
            "fractions: a group stretched one way keeps the other, a group moved keeps its places");
        Check(SmartLayout.Of([new(0, 0, 10, 10), new(0.02, 0, 10, 10)]) is null, "fractions: layers over each other are not a row");

        // A field, the file and undo
        var session = new EditorSession(home);
        string before = session.Document.Serialize();
        session.Select("mute");
        var card = new InspectorModel(session);
        card.Apply(card.Begin("X", "?")!, "15,5");
        card.Apply(card.Begin("W", "?")!, "100/3");
        var rect = session.RectOf("mute");
        var file = Document.Read(session.Document.Serialize());
        Check(rect is { X: 15.5, Width: 33.33 } && file.Serialize() == session.Document.Serialize() && new EditorSession(file).RectOf("mute") == rect && file.Serialize().Contains("15.5") &&
            new ControlBarModel(session).Text("X") == "15.5", "fractions: a field, the file and the canvas hold the same number");
        session.Nudge(1, 0);
        Check(session.RectOf("mute").X == 16.5 && session.Undo() && session.Undo() && session.Undo() && !session.CanUndo && session.Document.Serialize() == before, "fractions: an arrow key goes on from there, undo brings the file back byte for byte");
        Reject(() => session.EditProperty("mute", "W", "0.5"), "fractions: a size under a pixel");
        Reject(() => session.EditProperty("page-1", EditorSession.CanvasWidth, "1280.5", screen: true), "fractions: a canvas has whole pixels");

        // Copies, the clipboard and an agent
        session.SetRect("mute", session.RectOf("mute") with { X = 15.5 });
        session.DuplicateSelection();
        Check(session.RectOf(session.Selection!).X == 27.5, "fractions: a copy stands beside by whole pixels");
        session.Select("mute");
        var clip = LayerClip.Read(session.CopySelection().Write())!;
        session.DeleteSelection();
        session.PasteInPlace(clip);
        Check(session.RectOf("mute").X == 15.5, "fractions: the clipboard keeps them");
        var asked = EditorCommands.ApplyAll(home, JsonNode.Parse("""[{"op":"placeLayer","layer":"mute","x":15.5,"y":218},{"op":"moveLayer","layer":"mute","dx":0.25,"dy":0.125}]""")!.AsArray()).Document;
        Check(new EditorSession(asked).RectOf("mute") is { X: 15.75, Y: 218.13 }, "fractions: an agent's numbers are rounded to the hundredth");
        var past = home.WithRect("mute", new(-0.5, 218, 100.5, 48));
        Check(EditorCommands.Check(asked).Count == EditorCommands.Check(home).Count && EditorCommands.Check(past).Count(issue => (string?)issue!["layer"] == "mute") == 1 &&
            EditorCommands.Overview(Document.Read(past.Serialize()))["issues"]!.AsArray().Count == EditorCommands.Check(past).Count, "fractions: an agent reads a project that has them");
        Reject(() => EditorCommands.ApplyAll(home, JsonNode.Parse("""[{"op":"setCanvasSize","width":100.5,"height":100}]""")!.AsArray()), "fractions: an agent's canvas size");

        // Aligned to the middle of the screen: exact
        session = new(home);
        session.SetRect("mute", new(100, 100, 101, 50));
        session.Select("mute");
        session.AlignSelection(LayerAlign.HorizontalCenter);
        Check(session.RectOf("mute").X == (home.Size.Width - 101) / 2.0, "fractions: the middle of the screen is exact");
    }
}
