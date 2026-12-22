using System.IO;
using System.Text.Json.Nodes;
using Extron.Studio.Core;

// 05-010: alignment by selection without a key object. Input → expected result as written in
// docs/history/05-010-group-selection.md: Mute and Volume of Home line up inside their common frame (112, 218,
// 658 × 66), one layer lines up with its 1280 × 800 screen, one command is one undo step.
internal static partial class Program
{
    static void CheckAlignment(StudioDocument home, string root)
    {
        // The arithmetic: size and the other axis stay; a centre between two pixels rounds away from zero as Move does
        var frame = new PixelRect(10, 20, 100, 50);
        var box = new PixelRect(40, 30, 21, 10);
        Check(LayerGeometry.Align(box, frame, LayerAlign.Left) == box with { X = 10 } &&
            LayerGeometry.Align(box, frame, LayerAlign.HorizontalCenter) == box with { X = 50 } &&
            LayerGeometry.Align(box, frame, LayerAlign.Right) == box with { X = 89 } &&
            LayerGeometry.Align(box, frame, LayerAlign.Top) == box with { Y = 20 } &&
            LayerGeometry.Align(box, frame, LayerAlign.VerticalCenter) == box with { Y = 40 } &&
            LayerGeometry.Align(box, frame, LayerAlign.Bottom) == box with { Y = 60 } &&
            LayerGeometry.Align(new(0, 0, 3, 1), new(-10, 0, 10, 1), LayerAlign.HorizontalCenter).X == -7,
            "alignment arithmetic: whole pixels, size kept, half a pixel rounds away from zero");

        // Each direction on Mute (112, 218, 172 × 66) and Volume (330, 230, 440 × 40) of Home
        var mute = new PixelRect(112, 218, 172, 66);
        var volume = new PixelRect(330, 230, 440, 40);
        var expected = new Dictionary<LayerAlign, (PixelRect Mute, PixelRect Volume)>
        {
            [LayerAlign.Left] = (mute, volume with { X = 112 }),
            [LayerAlign.HorizontalCenter] = (mute with { X = 355 }, volume with { X = 221 }),
            [LayerAlign.Right] = (mute with { X = 598 }, volume),
            [LayerAlign.Top] = (mute, volume with { Y = 218 }),
            [LayerAlign.VerticalCenter] = (mute, volume with { Y = 231 }),
            [LayerAlign.Bottom] = (mute, volume with { Y = 244 }),
        };
        string untouched = home.Serialize();
        var start = new EditorSession(home);
        Check(start.RectOf("mute") == mute && start.RectOf("volume") == volume, "Home: Mute and Volume where the expectations start");
        var ids = Identities(start);
        foreach (var (align, (m, v)) in expected)
        {
            var s = new EditorSession(home);
            int notified = 0;
            s.Changed += () => notified++;
            s.SelectMany(["volume", "mute"]);
            notified = 0;
            s.AlignSelection(align);
            string after = s.Document.Serialize();
            Check(s.RectOf("mute") == m && s.RectOf("volume") == v && s.RectOf("card") == start.RectOf("card") &&
                s.RectOf("title") == start.RectOf("title") && s.Selected.Count == 2 && notified == 1 &&
                Identities(s).SequenceEqual(ids) && s.Document.Serialize() == home.AlignLayers(["mute", "volume"], align).Serialize(),
                $"{align}: Mute and Volume line up in their common frame; sizes, IDs and the other layers stay");
            Check(s.Undo() && !s.CanUndo && s.Document.Serialize() == untouched && s.Selected.Count == 2 &&
                s.Redo() && s.Document.Serialize() == after, $"{align}: one undo returns both, redo repeats it");
        }
        Check(home.Serialize() == untouched, "aligning leaves the source document alone");

        // Already in line: no new document and no undo step
        var still = new EditorSession(home);
        still.SelectMany(["mute", "title"]);
        int changes = 0;
        still.Changed += () => changes++;
        still.AlignSelection(LayerAlign.Left);
        Check(ReferenceEquals(home.AlignLayers(["mute", "title"], LayerAlign.Left), home) && !still.CanUndo && changes == 0,
            "a group already in line adds no undo step");

        // One layer: the screen is the frame, as Figma aligns a lone layer to its parent frame
        var one = new EditorSession(home);
        one.Select("mute");
        foreach (var (align, rect) in new (LayerAlign, PixelRect)[]
        {
            (LayerAlign.Right, mute with { X = 1108 }), (LayerAlign.Bottom, new(1108, 734, 172, 66)),
            (LayerAlign.HorizontalCenter, new(554, 734, 172, 66)), (LayerAlign.VerticalCenter, new(554, 367, 172, 66)),
            (LayerAlign.Left, new(0, 367, 172, 66)), (LayerAlign.Top, new(0, 0, 172, 66)),
        })
        {
            one.AlignSelection(align);
            Check(one.RectOf("mute") == rect, $"{align}: one layer lines up with its screen");
        }
        Check(Enumerable.Range(0, 6).All(_ => one.Undo()) && !one.CanUndo && one.Document.Serialize() == untouched,
            "one layer: each alignment is its own undo step");

        // Where it is not allowed: nothing selected, Logic, Try, layers of two screens, an unknown layer
        var audio = StudioDocument.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json")));
        var a = new EditorSession(audio);
        a.AlignSelection(LayerAlign.Left);
        Check(!a.CanAlign && !a.CanUndo, "nothing selected: alignment is off and does nothing");
        a.Select("open-audio");
        a.SetMode(EditorMode.Logic);
        Check(!a.CanAlign, "Logic: alignment is off");
        Reject(() => a.AlignSelection(LayerAlign.Left), "alignment in Logic");
        a.SetMode(EditorMode.Design);
        a.StartTry();
        Check(!a.CanAlign, "Try: alignment is off");
        a.StopTry();
        Check(a.CanAlign && !a.CanUndo, "Design: alignment is on for one layer");
        Reject(() => audio.AlignLayers(["open-audio", "open-volume"], LayerAlign.Top), "alignment across two screens");
        Reject(() => audio.AlignLayers(["open-audio", "nobody"], LayerAlign.Top), "alignment with an unknown layer");
        Reject(() => audio.AlignLayers([], LayerAlign.Top), "alignment without layers");

        // A popup is a screen of the panel's size too; links and IDs follow the layer
        a.Select("close-volume");
        a.AlignSelection(LayerAlign.Bottom);
        Check(a.RectOf("close-volume") == new PixelRect(24, 734, 172, 66) &&
            a.Document.Behavior!.Links.SequenceEqual(audio.Behavior!.Links) && Identities(a).SequenceEqual(Identities(new EditorSession(audio))),
            "a popup's button lines up with the popup; links, Object and Control IDs stay");

        // Save a copy and reopen it: the original file is untouched, rects, IDs and links come back
        string dir = Directory.CreateDirectory(Path.Combine(root, "align")).FullName;
        string original = Path.Combine(dir, "Audio.studio.json"), copy = Path.Combine(dir, "Audio copy.studio.json");
        using (ProjectFile.Create(original, audio)) { }
        byte[] bytes = File.ReadAllBytes(original);
        var opened = new EditorSession(ProjectFile.Open(original).Use(f => f.Saved));
        opened.Select("open-audio");
        opened.AlignSelection(LayerAlign.HorizontalCenter);
        opened.AlignSelection(LayerAlign.VerticalCenter);
        using (ProjectFile.Create(copy, opened.Document)) { }
        var reopened = new EditorSession(ProjectFile.Open(copy).Use(f => f.Saved));
        Check(File.ReadAllBytes(original).SequenceEqual(bytes) && reopened.Document.Serialize() == opened.Document.Serialize() &&
            reopened.RectOf("open-audio") == new PixelRect(554, 367, 172, 66) && Identities(reopened).SequenceEqual(Identities(new EditorSession(audio))) &&
            reopened.Document.Behavior!.Links.SequenceEqual(audio.Behavior!.Links),
            "an aligned copy reopens with its rects, Object IDs, Control IDs and links; the original file is untouched");
    }

    // Every layer's key, Object ID and Control ID in document order
    static List<string> Identities(EditorSession session) => [.. session.Screens.SelectMany(screen => screen.Layers)
        .Select(layer => $"{layer.Key}:{layer.Data["objectId"]}:{layer.Data["controlId"]}")];
}
