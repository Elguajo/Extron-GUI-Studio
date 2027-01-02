using System.IO;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;

// 05-145: a group folded to one row in the list of layers, and the lock or the eye drawn over several rows.
// Home, front first: volume, mute, title, card.
internal static partial class Program
{
    // The name of a group: "Group 1" by its key until the user gives another
    static void CheckGroupNames(Document home, string dir)
    {
        var session = new EditorSession(home);
        var list = new LayerList(session);
        var card = new InspectorModel(session);
        string Names(EditorSession of) => string.Join(" | ", new LayerList(of).Rows().Where(row => row.Group is not null).Select(row => row.Name));
        session.SelectMany(["card", "mute"]);
        session.GroupSelection();
        string plain = session.Document.Serialize();
        Check(Names(session) == "Group 1" && !plain.Contains("groupName") && session.SelectedGroup == "group-1" && list.CanRename && card.Read() is { Group: "Group 1", CanRename: true, Subject: InspectorSubject.Layers },
            "group name: by its number at first, and nothing of it in the file");

        // As the field of the list and of the inspector writes it
        var edit = card.Begin(InspectorModel.GroupName, "Group 1")!;
        card.Apply(edit, "  Sound  ");
        string named = session.Document.Serialize();
        Check(Names(session) == "Sound" && session.Layer("card")!.Name == "Card" && session.Layer("mute")!.GroupName == "Sound" && Stack(session) == "card title mute volume", "group name: typed for the group, its layers keep theirs");
        Check(named == Asked(home, """[{"op":"groupLayers","layers":["card","mute"]},{"op":"nameGroup","layers":["mute"],"name":"Sound"}]""").Serialize(), "group name: the same from an agent");
        Check(session.Document.ForPanel().Serialize() == home.ForPanel().Serialize(), "group name: the panel does not know it");
        Check(session.Undo() && session.Document.Serialize() == plain && Names(session) == "Group 1" && session.Redo() && Names(session) == "Sound", "group name: one step to undo");
        Reject(() => session.NameGroup("  "), "group name: an empty one");
        session.NameGroup("Group 1");
        Check(session.Document.Serialize() == plain && session.Undo(), "group name: its number typed back leaves nothing in the file");
        session.Select("mute");
        session.NameGroup("Other");
        Check(Names(session) == "Sound" && session.SelectedGroup is null && card.Read() is { Group: null }, "group name: one layer of it is renamed by itself");
        Reject(() => session.Document.NameGroup(["mute", "title"], "Two"), "group name: layers that are not one group");

        // Copies
        session.Pick("title");
        session.Pick("card");
        session.DuplicateSelection();
        Check(Names(session) == "Sound copy | Sound" && session.Undo(), $"group name: a duplicate is called a copy, as a layer is ({Names(session)})");
        session.Pick("card");  // what was made was selected, and undo took it away
        session.PasteInPlace(session.CopySelection());
        Check(Names(session) == "Sound | Sound" && session.Undo(), "group name: a pasted group keeps it");
        session.Select("mute");
        session.DuplicateSelection();
        Check(session.Layer(session.Selection)! is { Group: null, GroupName: null } && session.Undo(), "group name: not on a layer copied alone");

        // Into a larger group, and apart
        session.SelectMany(["card", "mute", "title"]);
        session.GroupSelection();
        Check(Names(session) == "Sound" && session.GroupOf("title").Count == 3 && session.Layer("title")!.GroupName == "Sound" && session.Undo(), "group name: a layer taken into the group leaves the name");
        session.SelectMany(["mute", "title"]);
        session.GroupSelection();
        Check(session.Layer("title")!.GroupName is null && session.Layer("mute")!.GroupName is null && session.Undo(), "group name: a part of it taken away does not take the name");
        session.Pick("volume");
        session.Pick("card");
        session.UngroupSelection();
        Check(session.Document.Serialize() == home.Serialize() && session.Undo(), "group name: gone with the group");

        // The file
        using (var project = ProjectFile.Create(Path.Combine(dir, "Names.studio.json"), session.Document))
            Check(Names(Reopened(project, session)) == "Sound" && session.Document.Serialize() == named, "group name: kept in the project");
        foreach (string wrong in new[] { "5", "\"\"", "\" \"", "null" })
            Reject(() => Document.Read(named.Replace("\"groupName\":\"Sound\"", $"\"groupName\":{wrong}")), $"a group name that is {wrong}");

        // Projects of earlier versions have groups without names
        foreach (string file in new[] { "groups-v2.jilo", "groups-studio-2.sgdl" })
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Versions", file), copy = Path.Combine(dir, "named-" + file);
            byte[] bytes = File.ReadAllBytes(path);
            using var old = ProjectFile.Open(path);
            var older = new EditorSession(old.Saved);
            var member = older.Screens.SelectMany(screen => screen.Layers).First(layer => layer.Group is not null);
            string ids = Holds(old.Saved), before = older.GroupName(member.Group!);
            var changed = old.Saved.NameGroup([member.Key], "Зал");
            old.SaveCopy(changed, copy).Dispose();
            var back = ProjectFile.Open(copy).Use(f => f.Saved);
            Check(before == "Group 1" && Holds(back) == ids && new EditorSession(back).GroupName(member.Group!) == "Зал" && back.NameGroup([member.Key], "Group 1").SameAs(old.Saved) &&
                File.ReadAllBytes(path).SequenceEqual(bytes), $"group name: {file} opens, its copy keeps the name, the IDs and the links, the original is untouched");
        }
    }

    static void CheckGroupRows(Document home)
    {
        var session = new EditorSession(home);
        var list = new LayerList(session);
        // A head as "+names" open and "-names" folded, a selected row with a star
        string Look() => string.Join(" ", list.Rows().Select(row => (row.Selected ? "*" : "") + (row.Key ?? (row.Open == true ? "+" : "-") + row.Name.Replace(" ", ""))));
        string Of(string key) => session.Layer(key)!.Group!;
        string document;

        session.SelectMany(["card", "mute"]);
        session.GroupSelection();
        document = session.Document.Serialize();
        string group = Of("card");
        Check(Look() == "volume *+Group1 *mute title *card" && list.Rows().Select(row => row.Level).SequenceEqual([0, 0, 1, 0, 1]) && list.Rows()[1] is { Key: null, Kind: "group", Layer: true } head && head.Group == group,
            $"group rows: a head over the front layer, a layer between the grouped ones keeps its place ({Look()})");
        // Blocks of selected rows: ^ joined to the one above, v to the one below, ~ paler
        string Blocks() => string.Join(" ", list.Rows().Select(row => (row.Key ?? "+") + (row.JoinsUp ? "^" : "") + (row.JoinsDown ? "v" : "") + (row.Pale ? "~" : "")));
        Check(Blocks() == "volume +v mute^~ title card~" && list.Rows().All(row => row.Gutter), $"group rows: a group taken whole is a block, its layers paler than the head ({Blocks()})");
        session.SelectMany(["volume", "mute", "title"]);
        Check(Blocks() == "volume + mutev title^ card", $"group rows: a part of a group is as any other selection ({Blocks()})");
        session.UngroupSelection();
        session.SelectMany(["volume", "mute", "title"]);
        Check(Blocks() == "volumev mute^v title^ card" && list.Rows().All(row => !row.Gutter), $"rows: selected ones side by side are one block ({Blocks()})");
        session.Select("title");
        Check(Blocks() == "volume mute title card", "rows: one selected row is a block of its own");
        session.Undo();
        var shown = list.Rows();
        session.Select("title");
        Check(ReferenceEquals(shown, list.Rows()) && Look() == "volume +Group1 mute *title card", "group rows: a selection keeps the rows");
        list.Fold(group);
        Check(Look() == "volume -Group1 *title" && list.RowOf("card") == 1 && list.RowOf("title") == 2 && session.Document.Serialize() == document && session.Selection == "title",
            "group rows: folded to one row; neither the document nor the selection changes");
        Check(new LayerList(session).Rows().Count == 3, "group rows: another list of the same project, as after a switch of tabs, has it folded");

        // What is taken with it
        list.PickGroup(group);
        Check(Look() == "volume *-Group1 title" && session.Selected.Count == 2, "group rows: the head takes the whole group and it stays folded");
        session.Pick("title");
        session.Pick("mute");
        Check(Look() == "volume *-Group1 title", "group rows: taken whole on the canvas it stays folded too");
        session.Pick("mute", alone: true);
        Check(Look() == "volume +Group1 *mute title card", "group rows: one layer of it taken on the canvas opens it");
        list.Fold(group);
        Check(Look() == "volume *-Group1 title" && Look() == "volume *-Group1 title", "group rows: folded after that it stays so, and shows that a part is selected");
        list.PickGroup(group, toggle: true);
        bool whole = session.Selected.Count == 2;
        list.PickGroup(group, toggle: true);
        Check(whole && session.Selected.Count == 0, "group rows: Ctrl takes the group in and out");
        list.Pick("volume");
        list.Pick("title", range: true);
        Check(session.Selected.Count == 4 && session.Selection == "volume", "group rows: a range over a folded group takes all of it");
        list.Pick("title");
        list.PickGroup(group, range: true);
        Check(session.Selected.ToHashSet().SetEquals(["mute", "card", "title"]) && session.Selection == "title", "group rows: a range ends at the head");
        session.Select("volume");
        list.Hold(list.Rows()[1]);
        Check(session.Selected.ToHashSet().SetEquals(["mute", "card"]), "group rows: the menu of the head is for the group");

        // The drag
        string Dropped(int gap)
        {
            bool moved = list.Drop(gap);
            string order = Stack(session);
            if (moved && order != "card title mute volume") session.Undo();
            return order;
        }
        Check(Dropped(0) == "title volume card mute" && Dropped(3) == "card mute title volume", "group rows: the folded group is dragged as one");
        session.Select("volume");
        Check(Dropped(2) == "card title volume mute" && Dropped(3) == "volume card title mute", "group rows: a drop under the head goes in front of the next row, below the last one to the back");
        session.Select("title");
        Check(Dropped(1) == "card mute title volume", "group rows: a drop over the head goes in front of the whole group");

        // The lock of a group
        list.ToggleLock(list.Rows()[1]);
        bool locked = session.Layer("card")!.Locked && session.Layer("mute")!.Locked && list.Rows()[1].Locked;
        list.ToggleLock(list.Rows()[1]);
        Check(locked && !session.Layer("card")!.Locked && session.Document.Serialize() == document && session.Undo() && session.Undo(), "group rows: the head locks and unlocks all of it, a step each");
        session.Lock(["card"], true);
        Check(!list.Rows()[1].Locked, "group rows: partly locked is not locked");
        list.ToggleLock(list.Rows()[1]);
        Check(session.Layer("mute")!.Locked && session.Layer("card")!.Locked && session.Undo() && session.Undo() && session.Document.Serialize() == document, "group rows: and a click locks the rest");

        session.SetMode(EditorMode.Logic);
        list.PickGroup(group);
        Check(Look().Contains('+') && session.Selected.Count <= 1, "group rows: in Logic the head only folds and opens");
        session.SetMode(EditorMode.Design);

        // A group that is gone leaves nothing to the next one
        list.Fold(group);
        session.Pick("mute");
        session.UngroupSelection();
        Check(Look() == "volume *mute title *card", "group rows: ungrouped, the rows are the layers again");
        session.SelectMany(["volume", "title"]);
        session.GroupSelection();
        Check(Of("volume") == group && list.Rows()[0].Open == true, "group rows: a new group starts open");
    }

    static void CheckRowSwipe(Document home)
    {
        var session = new EditorSession(home);
        var list = new LayerList(session);
        string before = session.Document.Serialize();
        string Locked() => string.Join(" ", list.Rows().Where(row => row.Locked).Select(row => row.Key ?? "group"));
        string Hidden() => string.Join(" ", list.Rows().Where(row => row.Hidden).Select(row => row.Key ?? "group"));

        list.BeginSwipe(0, hide: false);
        list.SwipeTo(2);
        list.SwipeTo(1);
        Check(Locked() == "volume mute title" && session.Document.Serialize() == before, "swipe: the rows passed show the lock at once, jumped over ones too; the document waits");
        list.EndSwipe(keep: false);
        Check(Locked() == "" && !session.CanUndo && !list.Swiping, "swipe: Esc leaves nothing");
        list.BeginSwipe(3, hide: false);
        list.SwipeTo(1);
        list.EndSwipe(keep: true);
        Check(Locked() == "mute title card" && session.Selection is null && session.Undo() && !session.CanUndo && session.Document.Serialize() == before, "swipe: upwards too, one undo step, the selection stays");

        session.Hide(["mute"], true);
        list.BeginSwipe(0, hide: true);
        list.SwipeTo(3);
        list.EndSwipe(keep: true);
        Check(Hidden() == "volume mute title card" && session.Undo() && Hidden() == "mute", "swipe: every row gets what the first one got, not its opposite");
        list.BeginSwipe(1, hide: true);
        list.SwipeTo(3);
        list.EndSwipe(keep: true);
        Check(Hidden() == "", "swipe: begun on a hidden row it shows");
        session.Undo();
        session.Undo();

        // Groups: folded it is passed whole, the head of an open one is not a layer on the way
        session.SelectMany(["card", "mute"]);
        session.GroupSelection();
        string group = session.Layer("card")!.Group!;
        list.BeginSwipe(0, hide: false);
        list.SwipeTo(1);
        list.EndSwipe(keep: true);
        Check(Locked() == "volume" && session.Undo(), "swipe: over the head of an open group");
        list.Fold(group);
        list.BeginSwipe(0, hide: false);
        list.SwipeTo(1);
        list.EndSwipe(keep: true);
        Check(Locked() == "volume group" && session.Layer("card")!.Locked && session.Undo(), "swipe: over a folded group");
        list.Fold(group);
        list.BeginSwipe(1, hide: false);
        list.EndSwipe(keep: true);
        Check(session.Layer("card")!.Locked && session.Layer("mute")!.Locked && session.Undo(), "swipe: begun on a head it takes the group");

        session.SetMode(EditorMode.Logic);
        list.BeginSwipe(0, hide: false);
        Check(!list.Swiping, "swipe: not in Logic");
    }
}
