using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Agent;
using Editor.Core.Panels;

// The first wave of tools for layers (docs/reference/DESIGN_TOOLS.ru.md): the list's drag (05-069), a copy that repeats
// (05-070), lock and hide (05-071). Home: Card, Title, Mute, Volume from the back to the front.
internal static partial class Program
{
    static void CheckLayerTools(Document home, string dir)
    {
        CheckListDrop(home, dir);
        CheckCopyRepeat(home);
        CheckLockAndHide(home, dir);
        CheckClipboard(home, dir);
        CheckGroups(home, dir);
        CheckGroupRows(home);
        CheckGroupNames(home, dir);
        CheckRowSwipe(home);
    }

    static string Stack(EditorSession session) => string.Join(" ", session.Screen(session.ActiveScreen).Layers.Select(layer => layer.Key));
    static Document Asked(Document document, string batch) => EditorCommands.ApplyAll(document, JsonNode.Parse(batch)!.AsArray()).Document;

    static void CheckListDrop(Document home, string dir)
    {
        var session = new EditorSession(home);
        var list = new LayerList(session);
        // The rows are front first: volume, mute, title, card. What a drag of a selection to a gap leaves, back first
        string Dropped(int gap, params string[] keys)
        {
            session.SelectMany(keys);
            var rects = session.Screen(session.ActiveScreen).Layers.ToDictionary(layer => layer.Key, layer => layer.Rect);
            list.Drop(gap);
            string order = Stack(session);
            if (rects.Any(pair => session.RectOf(pair.Key) != pair.Value)) throw new Exception("a drop in the list moved a layer on the canvas");
            if (order != "card title mute volume" && !(session.Undo() && !session.CanUndo && Stack(session) == "card title mute volume")) throw new Exception("a drop is not one undo step");
            return order;
        }
        Check(Dropped(0, "card") == "title mute volume card" && Dropped(4, "volume") == "volume card title mute" && Dropped(1, "card") == "title mute card volume",
            "list drop: above all, below all and between two rows, one undo step each");
        Check(Dropped(3, "card") == "card title mute volume" && Dropped(4, "card") == "card title mute volume" && !session.CanUndo,
            "list drop: a gap beside the row's own place changes nothing and makes no undo step");
        Check(Dropped(0, "card", "mute") == "title volume card mute" && Dropped(4, "volume", "title") == "title volume card mute",
            "list drop: several layers go together and keep their own order");
        Check(Dropped(2, "card", "volume", "mute") == "title card mute volume", "list drop: a gap inside the dragged rows gathers them");
        session.SelectMany(["card", "title", "mute", "volume"]);
        Check(!list.Drop(2) && !session.CanUndo, "list drop: every layer at once has nowhere to go");

        session.Select("card");
        list.Drop(0);
        var project = ProjectFile.Create(Path.Combine(dir, "ListDrop.studio.json"), session.Document);
        using (project)
        {
            var again = Reopened(project, session);
            Check(Stack(again) == "title mute volume card" && EditorSession.HitTest(again.Screens[0], 200, 240) == "card" &&
                again.Document.Serialize() == Asked(home, """[{"op":"reorderLayers","layers":["card"],"target":"volume","above":true}]""").Serialize(),
                "list drop: the raised layer is on top after save and reopen, the same as from an agent");
        }
        Reject(() => home.ReorderLayers(["card", "mute"], "mute", true), "layers placed next to one of themselves");
        session.SetMode(EditorMode.Logic);
        Check(!list.Drop(4), "list drop: Logic keeps the order");
    }

    static void CheckCopyRepeat(Document home)
    {
        var session = new EditorSession(home);
        var mute = session.RectOf("mute");
        session.Select("mute");
        session.CopyLayers(new Dictionary<string, PixelRect> { ["mute"] = mute with { X = mute.X + 100 } }, session.ActiveScreen);
        string first = session.Selection!;
        Check(first != "mute" && session.RectOf("mute") == mute && session.RectOf(first) == mute with { X = mute.X + 100 } &&
            session.Undo() && !session.CanUndo && session.Document.Serialize() == home.Serialize() && session.Redo(), "copy by a drag: the layer stays, its copy lands aside, one undo step");
        session.Select(first);
        session.Undo();
        session.Select("mute");
        session.CopyLayers(new Dictionary<string, PixelRect> { ["mute"] = mute with { X = mute.X + 100 } }, session.ActiveScreen);
        session.DuplicateSelection();
        session.DuplicateSelection();
        var row = session.Screens[0].Layers.Where(layer => layer.Kind == "button").ToList();
        Check(row.Select(layer => layer.X - mute.X).SequenceEqual([0, 100, 200, 300]) && row.All(layer => layer.Y == mute.Y), "Ctrl+D after the drag goes on by the same 100 px");
        Check(row.Select(layer => layer.Data.Id("controlId")).Distinct().Count() == 4 && row.Select(layer => layer.Data.Id("objectId")).Distinct().Count() == 4,
            "every copy has a Control ID and an Object ID of its own");

        // The copy moved by hand or by the arrows: its whole way from the original counts
        session.Nudge(0, 10);
        session.DuplicateSelection();
        Check(session.RectOf(session.Selection!) == mute with { X = mute.X + 400, Y = mute.Y + 20 }, "Ctrl+D repeats the copy's way after it was moved too");
        // Another selection in between ends the row
        string last = session.Selection!;
        session.Select("mute");
        session.Select(last);
        session.DuplicateSelection();
        Check(session.RectOf(session.Selection!) == mute with { X = mute.X + 412, Y = mute.Y + 32 }, "a new selection ends the row: the next copy is 12 px aside");

        session = new EditorSession(home);
        session.SelectMany(["title", "mute"]);
        session.DuplicateSelection();
        Check(session.Selected.Count == 2 && session.SelectionBounds!.Value.X == Math.Min(home_X("title"), home_X("mute")) + 12, "Ctrl+D on a group: 12 px aside as before");
        session.Nudge(0, 200);
        session.DuplicateSelection();
        Check(session.SelectionBounds!.Value.Y - new EditorSession(home).RectOf("title").Y == 2 * 212, "a group repeats its way too");
        double home_X(string key) => new EditorSession(home).RectOf(key).X;

        var audio = Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json")));
        session = new EditorSession(audio);
        session.Select("open-audio");
        var there = session.RectOf("open-audio") with { X = 700 };
        session.CopyLayers(new Dictionary<string, PixelRect> { ["open-audio"] = there }, "audio");
        string moved = session.Selection!;
        Check(session.OwnerOf(moved)!.Key == "audio" && session.RectOf(moved) == there && session.OwnerOf("open-audio")!.Key == "home" &&
            session.LinksFrom("open-audio").Count == 1 && session.LinksFrom(moved) is [{ Target: "audio" }], "a copy dragged to another page: the button stays, the copy leads to the same page");
        session.DuplicateSelection();
        Check(session.RectOf(session.Selection!).X == 712, "Ctrl+D there does not repeat a way between two pages");
        session.Undo();
        Check(session.Undo() && !session.CanUndo && session.Document.Serialize() == audio.Serialize(), "a copy to another page is one undo step");
    }

    static void CheckLockAndHide(Document home, string dir)
    {
        var session = new EditorSession(home);
        var list = new LayerList(session);
        string before = home.Serialize();
        var rows = list.Rows();
        list.ToggleLock("card");
        Check(session.Layer("card") is { Locked: true, Hidden: false } && ReferenceEquals(rows, list.Rows()) && rows[3] is { Layer: true, Locked: true } && session.Selection is null,
            "lock: the row's lock turns on, the rows and the selection stay");
        Check(session.Document.Serialize() == Asked(home, """[{"op":"lockLayers","layers":["card"],"locked":true}]""").Serialize() &&
            session.Undo() && !session.CanUndo && session.Document.Serialize() == before && session.Redo(), "lock: the same document from an agent, one undo step");
        // Card lies behind Mute and round it
        var screen = session.Screens[0];
        Check(session.PickAt(screen, 80, 70) is null && session.PickAt(screen, 130, 230) == "mute" && EditorSession.HitTest(screen, 80, 70) == "card",
            "lock: the mouse passes over the layer and takes the others");
        session.SelectAll();
        Check(session.Selected.SequenceEqual(["title", "mute", "volume"]), "lock: Select all leaves the layer out");

        session.Select("card");
        var rect = session.RectOf("card");
        session.Nudge(10, 0);
        Check(session.RectOf("card") == rect && !session.CanAlign, "lock: the arrows and the alignment leave the layer in place");
        session.SelectMany(["card", "mute"]);
        session.Nudge(10, 0);
        Check(session.RectOf("mute").X == 112 && !session.CanAlign && !session.CanMatch, "lock: a selection with a locked layer stays whole");
        Reject(() => session.SetRect("card", rect with { X = 0 }), "a locked layer moved by its field");
        Reject(() => Asked(session.Document, """[{"op":"setRect","layer":"card","x":0,"y":0,"width":10,"height":10}]"""), "a locked layer moved by an agent");
        session.Select("card");
        session.EditProperty("card", "name", "Back");
        session.ReorderSelection(up: true);
        Check(session.Layer("card")!.Name == "Back" && Stack(session) == "title card mute volume", "lock: the name, the look and the order stay open");
        session.DuplicateSelection();
        Check(session.SelectedLayers is [{ Locked: false }] && session.RectOf(session.Selection!) == rect with { X = rect.X + 12, Y = rect.Y + 12 }, "lock: a copy of the layer is free");
        session.Undo();
        session.Lock(["card"], false);
        Check(session.Document.Serialize() == home.WithProperty("card", "name", "Back").StepLayers(["card"], forward: true).Serialize(), "unlock: nothing of the lock stays in the file");

        // Hidden
        session = new EditorSession(home);
        list = new LayerList(session);
        session.Select("mute");
        list.ToggleHidden("mute");
        screen = session.Screens[0];
        Check(session.SelectionHidden && list.Rows()[1].Hidden && EditorSession.HitTest(screen, 130, 230) == "card" && session.PickAt(screen, 130, 230) == "card" && session.Selection == "mute",
            "hide: the layer is not there for the mouse and stays selected in the list");
        Check(session.Document.Serialize() == Asked(home, """[{"op":"hideLayers","layers":["mute"],"hidden":true}]""").Serialize(), "hide: the same document from an agent");
        int marks = new ControlBarModel(session).SimilarCount;
        session.SelectAll();
        Check(marks == 1 && session.Selected.SequenceEqual(["card", "title", "volume"]), "hide: Select all leaves the layer out");
        session.Lock(["card"], true);
        var project = ProjectFile.Create(Path.Combine(dir, "Flags.studio.json"), session.Document);
        using (project)
        {
            var again = Reopened(project, session);
            Check(again.Layer("mute") is { Hidden: true, Locked: false } && again.Layer("card") is { Locked: true } && again.Document.Serialize() == session.Document.Serialize(), "lock and hide: kept in the project after save and reopen");
        }
        var panel = session.Document.ForPanel();
        Check(string.Join(" ", new EditorSession(panel).Screens[0].Layers.Select(layer => layer.Key)) == "card title mute volume" && !panel.Serialize().Contains("\"locked\"") && !panel.Serialize().Contains("\"hidden\"") &&
            ReferenceEquals(home.ForPanel(), home), "for a panel: every layer, the hidden one too, without the marks of the editor; without them the document itself");

        var audio = Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json")));
        var linked = audio.HideLayers(["open-audio"], true);
        Check(linked.Behavior!.Links.Count == audio.Behavior!.Links.Count && linked.ForPanel().Serialize() == audio.Serialize(),
            "for a panel: a hidden button keeps its links");
        var run = new EditorSession(linked);
        run.StartTry();
        run.TryPress(130, 230);
        run.TryRelease();
        Check(run.TryPage == "home", "hide: Try does not press the button");
        run = new EditorSession(audio.LockLayers(["open-audio"], true));
        run.StartTry();
        run.TryPress(130, 230);
        run.TryRelease();
        Check(run.TryPage == "audio", "lock: Try presses the button as usual");
        var bad = home.Snapshot();
        bad["layers"]![2]!["locked"] = "yes";
        Reject(() => Document.Read(bad.ToJsonString()), "a lock that is not true or false");
    }
}
