using System.IO;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;

// 05-010: equal gaps by selection without a key object. Input → expected result as written in
// docs/history/05-010-group-selection.md: Title, Mute and Volume of Home share the free space of their common frame
// (gaps of 7 px), or stand 16 px apart from Title down.
internal static partial class Program
{
    static void CheckSpacing(Document home, string root)
    {
        // The arithmetic: what does not divide leaves parts of a pixel, the frame and the order given stay
        PixelRect[] four = [new(40, 5, 10, 10), new(0, 1, 10, 10), new(12, 2, 10, 10), new(20, 3, 10, 10)];
        var shared = LayerGeometry.Space(four, LayerAxis.Horizontal);
        Check(shared.SequenceEqual([four[0], four[1], four[2] with { X = 13.33 }, four[3] with { X = 26.67 }]) &&
            LayerGeometry.Space(shared, LayerAxis.Horizontal).SequenceEqual(shared), "equal gaps: what does not divide is shared to the hundredth, the outer layers stay, repeating changes nothing");
        PixelRect[] crowded = [new(0, 0, 50, 10), new(10, 0, 50, 10), new(50, 0, 50, 10)];
        Check(LayerGeometry.Space(crowded, LayerAxis.Horizontal).Select(r => r.X).SequenceEqual([0, 25, 50]), "layers wider than their frame overlap equally");
        Check(LayerGeometry.Gap([new(0, 0, 10, 10), new(36, 0, 10, 10), new(18, 0, 10, 10)], LayerAxis.Horizontal) == 8 &&
            LayerGeometry.Gap([new(0, 0, 10, 10), new(10, 0, 10, 10)], LayerAxis.Horizontal) == 0 &&
            LayerGeometry.Gap(four, LayerAxis.Horizontal) is null && LayerGeometry.Gap(crowded, LayerAxis.Horizontal) is null &&
            LayerGeometry.Gap(four[..1], LayerAxis.Horizontal) is null, "the gap is read when it is the same everywhere and nothing overlaps");
        PixelRect[] five = [new(500, 7, 80, 40), new(0, 7, 60, 40), new(90, 7, 100, 40), new(300, 7, 70, 40), new(210, 7, 60, 40)];
        var row = LayerGeometry.Space(five, LayerAxis.Horizontal, 16);
        Check(row.Select(r => r.X).SequenceEqual([354, 0, 76, 268, 192]) && LayerGeometry.Gap(row, LayerAxis.Horizontal) == 16,
            "five sources, gap 16: every gap is 16 and the first button stays");

        string untouched = home.Serialize();
        string[] keys = ["volume", "title", "mute"];
        var ids = Identities(new EditorSession(home));
        void Spaced(string name, Action<EditorSession> act, PixelRect title, PixelRect mute, PixelRect volume, int? gap, LayerAxis axis)
        {
            var s = new EditorSession(home);
            s.SelectMany(keys);
            int notified = 0;
            s.Changed += () => notified++;
            act(s);
            string after = s.Document.Serialize();
            Check(s.RectOf("title") == title && s.RectOf("mute") == mute && s.RectOf("volume") == volume && s.SelectionGap(axis) == gap &&
                s.RectOf("card") == new PixelRect(72, 64, 800, 320) && notified == 1 && s.Selected.Count == 3 && Identities(s).SequenceEqual(ids), name);
            act(s);
            Check(notified == 1 && s.Undo() && !s.CanUndo && s.Document.Serialize() == untouched && s.Redo() && s.Document.Serialize() == after,
                name + ": repeating adds no step, one undo returns all, redo repeats");
        }
        PixelRect t = new(112, 108, 390, 56), m = new(112, 218, 172, 66), v = new(330, 230, 440, 40);
        Spaced("equal vertical gaps on Home are 7 px", s => s.SpaceSelection(LayerAxis.Vertical), t, m with { Y = 171 }, v with { Y = 244 }, 7, LayerAxis.Vertical);
        Spaced("a gap of 16 px from the first layer down", s => s.SpaceSelection(LayerAxis.Vertical, 16), t, m with { Y = 180 }, v with { Y = 262 }, 16, LayerAxis.Vertical);
        Spaced("a horizontal gap of 0 px", s => s.SpaceSelection(LayerAxis.Horizontal, 0), t with { X = 112 }, m with { X = 502 }, v with { X = 674 }, 0, LayerAxis.Horizontal);
        Check(home.Serialize() == untouched, "spacing leaves the source document alone");

        // The card's field: a number sets the gap, text and numbers out of range are refused, another group drops the edit
        var session = new EditorSession(home);
        session.SelectMany(["mute", "volume"]);
        var card = new InspectorModel(session);
        var edit = card.Begin(InspectorModel.GapX, "46")!;
        card.Apply(edit, "46");
        bool same = !session.CanUndo;
        card.Apply(edit, "20");
        Check(same && session.RectOf("mute") == m && session.RectOf("volume") == v with { X = 304 } && session.SelectionGap(LayerAxis.Horizontal) == 20 &&
            session.Undo() && !session.CanUndo, "the gap field: two layers, the first stays, one undo step");
        foreach (string bad in new[] { "abc", "", "-1", "1281", "1.555" }) Reject(() => card.Apply(edit, bad), $"gap field: \"{bad}\"");
        Check(!session.CanUndo && card.Holds(edit), "a refused gap changes nothing");
        session.SelectMany(["mute", "volume", "title"]);
        Check(!card.Holds(edit), "another group of layers drops the edit");

        // 05-014: to the front and the back; the group keeps its own order, layers already there add no step
        var stack = new EditorSession(home);
        string Order() => string.Join(",", stack.Screen("home").Layers.Select(layer => layer.Key));
        stack.SelectMany(["mute", "card"]);
        stack.StackSelection(front: true);
        Check(Order() == "title,volume,card,mute" && Identities(stack).Order().SequenceEqual(ids.Order()), "to the front: the group keeps its order and IDs");
        stack.StackSelection(front: true);
        Check(stack.Undo() && !stack.CanUndo && stack.Document.Serialize() == untouched, "already at the front: no second step");
        stack.StackSelection(front: false);
        Check(Order() == "card,mute,title,volume" && ReferenceEquals(stack.Document, stack.Document.StackLayers(["card", "mute"], front: false)), "to the back, and once more changes nothing");

        // Where it is not allowed
        session.SelectMany(["mute", "volume"]);
        session.SpaceSelection(LayerAxis.Horizontal);
        Check(!session.CanSpace && !session.CanUndo, "two layers: nothing to share out");
        session.SelectMany(keys);
        session.SetMode(EditorMode.Logic);
        Check(!session.CanSpace && card.Begin(InspectorModel.GapX, "1") is null, "Logic: equal gaps are off");
        Reject(() => session.SpaceSelection(LayerAxis.Horizontal), "equal gaps in Logic");

        // Links and IDs follow the layers; a saved copy reopens the same and the original file is untouched
        var audio = Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json")));
        string dir = Directory.CreateDirectory(Path.Combine(root, "space")).FullName;
        string original = Path.Combine(dir, "Audio.studio.json"), copy = Path.Combine(dir, "Audio copy.studio.json");
        using (ProjectFile.Create(original, audio)) { }
        byte[] bytes = File.ReadAllBytes(original);
        var opened = new EditorSession(ProjectFile.Open(original).Use(f => f.Saved));
        opened.Select("open-audio");
        opened.DuplicateSelection();
        opened.SelectAll();
        var (named, links) = (Identities(opened), opened.Document.Behavior!.Links);
        opened.SpaceSelection(LayerAxis.Vertical, 24);
        using (ProjectFile.Create(copy, opened.Document)) { }
        var reopened = new EditorSession(ProjectFile.Open(copy).Use(f => f.Saved));
        Check(opened.SelectionGap(LayerAxis.Vertical) == 24 && File.ReadAllBytes(original).SequenceEqual(bytes) && reopened.Document.Serialize() == opened.Document.Serialize() &&
            Identities(reopened).SequenceEqual(named) && reopened.Document.Behavior!.Links.SequenceEqual(links),
            "a spaced copy reopens with its rects, Object IDs, Control IDs and links; the original file is untouched");
    }
}
