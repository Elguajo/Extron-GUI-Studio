using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;

// Cut, copy and paste (05-075) and groups (05-076). Home: Card, Title, Mute, Volume from the back to the front.
internal static partial class Program
{
    static Document AudioSample() => Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json")));
    // The sample's second page is a dead end; here Close leads home, so nothing is to be warned of
    static Document AudioWithWayBack() => AudioSample().AddLink("close-volume", ControlEvent.Release, LinkAction.Navigate, "home").Document;
    static (int Object, int? Control) Ids(EditorSession session, string key) =>
        (session.Layer(key)!.Data.Id("objectId"), session.Layer(key)!.Data.FindId("controlId"));

    // 05-084: a menu is linked once and copied to every page
    static void CheckCopiedLinks(Document audio)
    {
        var session = new EditorSession(audio);
        session.AddScreen(popup: false);
        session.AddScreen(popup: true);
        string popup = session.ActiveScreen, start = session.Document.Serialize();
        session.Select("open-audio");
        var clip = LayerClip.Read(session.CopySelection().Write())!;
        session.PasteOnPages(clip);
        var menu = session.Document.Behavior!.Links.Where(link => link.Target == "audio" && link.Action == LinkAction.Navigate).ToList();
        Check(menu.Count == 3 && menu.Select(link => session.OwnerOf(link.Source)!.Key).SequenceEqual(["home", "audio", "page-1"]) &&
            session.Document.Behavior.Links.Select(link => link.Key).Distinct().Count() == 5 && session.Undo() && session.Document.Serialize() == start,
            "paste on all pages: every copy leads where the original does, one undo step");

        session.Select("close-volume");
        clip = session.CopySelection();
        session.ShowScreen(popup);
        session.PasteInPlace(clip);
        Check(session.LinksFrom(session.Selection!) is [{ Action: LinkAction.HidePopup } link] && link.Target == popup, "Close pasted on another popup closes that one");
        session.Undo();
        session.ShowScreen("home");
        session.PasteInPlace(clip);
        Check(session.LinksFrom(session.Selection!) is [{ Action: LinkAction.HidePopup, Target: "volume" }], "Close pasted on a page still closes its popup");
        session.Undo();
        session.Select("close-volume");
        session.CopyLayers(new Dictionary<string, PixelRect> { ["close-volume"] = session.RectOf("close-volume") }, popup);
        Check(session.OwnerOf(session.Selection!)!.Key == popup && session.LinksFrom(session.Selection!) is [{ Action: LinkAction.HidePopup } dragged] && dragged.Target == popup &&
            session.LinksFrom("close-volume") is [{ Target: "volume" }], "the same for a copy dragged there; the original stays as it was");

        session = new EditorSession(audio);
        session.SetMode(EditorMode.Logic);
        session.CreateLink("open-audio", "volume");
        session.SetMode(EditorMode.Design);
        session.Select("open-audio");
        session.DuplicateSelection();
        Check(session.LinksFrom(session.Selection!).Select(link => link.Target).SequenceEqual(["audio", "volume"]) && session.Undo() && session.LinksFrom("open-audio").Count == 2, "Ctrl+D copies several links in their order");
        session.SetMode(EditorMode.Logic);
        session.EditLink(session.LinksFrom("open-audio")[0].Key, null);
        session.SetMode(EditorMode.Design);
        var lost = audio.WithLinks([.. audio.Behavior!.Links, new VisualLink("lost", "open-audio", ControlEvent.Press, LinkAction.Navigate, "gone")]).DuplicateLayer("open-audio");
        Check(lost.Document.Behavior!.Issues.Count == 1 && lost.Document.Behavior.Links.Count(link => link.Source == lost.Key) == 1, "a copy does not repeat a broken link");
    }

    static void CheckClipboard(Document home, string dir)
    {
        // Cut and paste in one project: the same layer on another page
        var audio = AudioSample();
        var session = new EditorSession(audio);
        LayerClip Cut(params string[] keys)
        {
            LayerClip? held = null;
            session.SelectMany(keys);
            session.CutSelection(clip => held = LayerClip.Read(clip.Write()));
            return held!;
        }
        var ids = Ids(session, "open-audio");
        var rect = session.RectOf("open-audio");
        var clip = Cut("open-audio");
        Check(session.OwnerOf("open-audio") is null && session.LinksFrom("open-audio").Count == 0 && session.Selection is null, "cut: the button goes with its links");
        session.ShowScreen("audio");
        session.PasteInPlace(clip);
        Check(session.OwnerOf("open-audio")!.Key == "audio" && session.RectOf("open-audio") == rect && Ids(session, "open-audio") == ids && session.Selection == "open-audio" &&
            session.LinksFrom("open-audio") is [{ Key: "to-audio", Target: "audio" }], "cut, paste in place: the same place, Object ID, Control ID and link on another page");
        session.PasteInPlace(clip);
        string second = session.Selection!;
        Check(second != "open-audio" && Ids(session, second) is var fresh && fresh.Object != ids.Object && fresh.Control != ids.Control &&
            session.LinksFrom(second) is [{ Target: "audio", Action: LinkAction.Navigate, Key: not "to-audio" }], "a second paste is a copy: IDs and links of its own");
        Check(session.Undo() && session.Undo() && session.Undo() && !session.CanUndo && session.Document.Serialize() == audio.Serialize(), "cut and each paste are one undo step");

        // At the mouse (05-134): the corner of the frame stands there, and the whole of it stays inside the screen
        session.Select("open-audio");
        clip = LayerClip.Read(session.CopySelection().Write())!;
        var whole = session.Document.Serialize();
        var stood = session.RectOf("open-audio");
        session.PasteHere(clip, 40.4, 30.6);
        bool there = session.RectOf(session.Selection!) == stood with { X = 40, Y = 31 };
        session.PasteHere(clip, 40.4, 30.6);
        Check(there && session.RectOf(session.Selection!) == stood with { X = 40 + Document.CopyShift, Y = 31 + Document.CopyShift }, "paste here: at the mouse, the second one beside the first");
        session.PasteHere(clip, session.Size.Width - 1, -5);
        Check(session.RectOf(session.Selection!) == stood with { X = session.Size.Width - stood.Width, Y = 0 }, "paste here: at the edge it stays inside the screen");
        for (int i = 0; i < 3; i++) session.Undo();
        session.Lock(["open-audio"], true);
        var at = EditorSession.LayersAt(session.Screen(session.ActiveScreen), stood.X + 1, stood.Y + 1);
        bool locked = at.Any(layer => layer.Key == "open-audio") && session.PickAt(session.Screen(session.ActiveScreen), stood.X + 1, stood.Y + 1) != "open-audio";
        session.Undo();
        session.Hide(["open-audio"], true);
        bool hidden = EditorSession.LayersAt(session.Screen(session.ActiveScreen), stood.X + 1, stood.Y + 1).All(layer => layer.Key != "open-audio");
        Check(locked && hidden && session.Undo() && session.Document.Serialize() == whole, "layers at a point: a locked one is among them, a hidden one is not");

        // The clipboard refused: nothing is lost
        session.Select("open-audio");
        try { session.CutSelection(_ => throw new IOException()); } catch (IOException) { }
        Check(!session.CanUndo && session.OwnerOf("open-audio")!.Key == "home", "cut: a busy clipboard leaves the layer in place");

        // A link whose page went away meanwhile does not come back
        session.ShowScreen("home");
        session.AddScreen(popup: false);
        string page = session.ActiveScreen;
        session.SetMode(EditorMode.Logic);
        session.CreateLink("open-audio", page);
        session.SetMode(EditorMode.Design);
        clip = Cut("open-audio");
        for (int i = 0; i < 3; i++) session.Undo();
        session.Select("open-audio");
        session.DeleteSelection();
        session.PasteInPlace(clip);
        Check(session.LinksFrom("open-audio") is [{ Target: "audio" }], "cut: a link to a page that is gone stays out");

        // Copy
        session = new EditorSession(home);
        session.SelectMany(["card", "mute"]);
        session.Lock(["card"], true);
        clip = session.CopySelection();
        int undone = session.Selected.Count;
        session.PasteInPlace(clip);
        Check(undone == 2 && session.Selected.Count == 2 && session.Screens[0].Layers.Count == 6 && session.SelectedLayers.All(layer => !layer.Locked) &&
            session.SelectedLayers.Zip(["card", "mute"]).All(pair => pair.First.Rect == session.RectOf(pair.Second) && pair.First.Name == session.Layer(pair.Second)!.Name && Ids(session, pair.First.Key) != Ids(session, pair.Second)),
            "copy, paste in place: over the originals, in their order, free, named the same, with new IDs");
        session = new EditorSession(home);
        session.Select("mute");
        clip = session.CopySelection();
        var size = session.RectOf("mute");
        session.Paste(clip, (600, 400));
        Check(session.RectOf(session.Selection!) == size with { X = 600 - size.Width / 2, Y = 400 - size.Height / 2 }, "paste: round the middle of the view");
        session.Paste(clip, (600, 400));
        Check(session.RectOf(session.Selection!) == size with { X = 612 - size.Width / 2, Y = 412 - size.Height / 2 }, "paste again: 12 px aside, not over the first");
        session.Paste(clip, (0, 5000));
        Check(session.RectOf(session.Selection!) == size with { X = 0, Y = 800 - size.Height }, "paste at the edge: inside the screen");
        session.Paste(clip);
        Check(session.RectOf(session.Selection!) == size with { X = 640 - size.Width / 2, Y = 400 - size.Height / 2 }, "paste with the screen out of sight: its middle");

        // Another project: free numbers stay, links do not come along even where a page has the same key
        session = new EditorSession(audio);
        clip = Cut("open-audio");
        var other = new EditorSession(audio.DeleteLayer("open-audio"));
        other.PasteInPlace(LayerClip.Read(clip.Write())!);
        Check(Ids(other, "open-audio") == ids && other.LinksFrom("open-audio").Count == 0, "another project: the IDs stay while they are free, the links do not come");
        other = new EditorSession(home);
        other.PasteInPlace(clip);
        Check(other.Screens[0].Layers.Count == 5, "a project with one page and no links takes layers too");

        // All pages
        session = new EditorSession(audio);
        session.AddScreen(popup: false);
        session.Select("open-audio");
        clip = session.CopySelection();
        string before = session.Document.Serialize();
        Check(session.PasteOnPages(clip) && session.Screen("home").Layers.Count == 1 && session.Screen("audio").Layers.Count == 2 && session.Screen("page-1").Layers.Count == 1 && session.Screen("volume").Layers.Count == 1,
            "paste on all pages: not on the popup and not over the original");
        Check(session.Screens.SelectMany(screen => screen.Layers).Select(layer => layer.Data.Id("controlId")).Distinct().Count() == 5 && session.Undo() && session.Document.Serialize() == before, "paste on all pages: Control IDs of their own, one undo step");
        clip = Cut("open-audio");
        session.PasteOnPages(clip);
        Check(session.Screen("home").Layers.Count == 1 && Ids(session, "open-audio") == ids && session.OwnerOf("open-audio")!.Key == "home" && session.Selection == "open-audio", "cut, paste on all pages: the page shown keeps the IDs");
        var single = new EditorSession(home);
        single.Select("mute");
        Check(!single.PasteOnPages(single.CopySelection()) && !single.CanUndo, "paste on all pages: nothing to do where the copied layer lies");
        Check(Asked(audio, """[{"op":"copyLayersToScreens","layers":["open-audio"],"screens":["audio","volume"]}]""") is var spread &&
            new EditorSession(spread) is var seen && seen.Screen("audio").Layers.Count == 2 && seen.Screen("volume").Layers.Count == 2 && spread.Behavior!.Links.Count == 5, "copies on other screens from an agent, with their links");
        CheckCopiedLinks(audio);

        // What is not the editor's
        string good = clip.Write();
        string Bad(Action<JsonObject> change) { var node = JsonNode.Parse(good)!.AsObject(); change(node); return node.ToJsonString(); }
        var layer = (JsonObject node) => node["layers"]![0]!.AsObject();
        Check(LayerClip.Read(good) is not null && new[] { null, "", "text", "[]", "{}", good[..^5], Bad(n => n["schema"] = "jilo/layers-3"), Bad(n => n["layers"] = new JsonArray()), Bad(n => n.Remove("links")),
            Bad(n => layer(n)["kind"] = "rocket"), Bad(n => layer(n)["key"] = "A B"), Bad(n => layer(n).Remove("key")), Bad(n => layer(n)["rect"] = "0 0 5 5"), Bad(n => layer(n)["rect"] = new JsonArray(0, 0, 0, 5)) }
            .All(text => LayerClip.Read(text) is null), "a clipboard with anything else is no clip");

        // Everything back at once
        session = new EditorSession(home);
        session.Lock(["card", "mute"], true);
        session.Hide(["title"], true);
        session.Select("volume");
        Check(session.CanUnlockAll && session.CanShowAll, "unlock all, show all: ready");
        session.UnlockAll();
        Check(!session.CanUnlockAll && session.Selected.SequenceEqual(["card", "mute"]) && session.Layer("title")!.Hidden, "unlock all: what was locked is selected, the hidden stays");
        session.ShowAll();
        Check(!session.CanShowAll && session.Selected.SequenceEqual(["title"]) && session.Document.Serialize() == home.Serialize() && session.Undo() && session.Undo() && session.CanUnlockAll, "show all: an undo step of its own");
        session.SetMode(EditorMode.Logic);
        Check(!session.CanUnlockAll && !session.CanShowAll, "Logic: neither");
    }

    static void CheckGroups(Document home, string dir)
    {
        var session = new EditorSession(home);
        string before = home.Serialize();
        session.Select("mute");
        Check(!session.CanGroup && !session.CanUngroup, "group: one layer is none");
        session.SelectMany(["card", "mute"]);
        session.GroupSelection();
        Check(session.GroupOf("card").SequenceEqual(["card", "mute"]) && Stack(session) == "card title mute volume" && !session.CanGroup && session.CanUngroup, "group: the two are together, the stack stays");
        Check(session.Document.Serialize() == Asked(home, """[{"op":"groupLayers","layers":["mute","card"]}]""").Serialize() && session.Document.ForPanel().Serialize() == before, "group: the same from an agent, the panel does not know it");
        Check(new LayerList(session).Rows().Where(row => row.Grouped).Select(row => row.Key).SequenceEqual(["mute", "card"]), "group: marked in the list");

        // What a click takes
        session.Pick("title");
        session.Pick("mute");
        Check(session.Selected.SequenceEqual(["card", "mute"]), "group: a click takes it whole, the clicked layer leads");
        session.Pick("card", alone: true);
        Check(session.Selected.SequenceEqual(["card"]), "group: Ctrl takes one layer");
        session.Pick("mute");
        Check(session.Selected.SequenceEqual(["mute"]), "inside the group a click takes one layer");
        session.TogglePick("card");
        session.Pick("title");
        session.Pick("card");
        Check(session.Selected.SequenceEqual(["mute", "card"]), "after a click elsewhere the group is whole again");
        session.TogglePick("volume");
        session.TogglePick("mute");
        Check(session.Selected.SequenceEqual(["volume"]), "Shift takes the whole group out");
        session.TogglePick("mute");
        Check(session.Selected.Count == 3 && session.Selection == "mute" && session.CanGroup, "and in");

        // Copies
        session.DuplicateSelection();
        var copies = session.SelectedLayers.Select(layer => layer.Group).ToList();
        Check(copies.OfType<string>().ToList() is [var one, var two] && one == two && one != session.Layer("card")!.Group && session.GroupOf("card").Count == 2, "copies of a group are a group of their own");
        session.Undo();
        session.Select("mute");
        session.DuplicateSelection();
        Check(session.Layer(session.Selection)!.Group is null, "a member copied alone is free");
        session.Undo();
        session.Pick("title");
        session.Pick("card");
        session.PasteInPlace(session.CopySelection());
        Check(session.GroupOf(session.Selection!).Count == 2 && session.GroupOf("card").Count == 2, "a pasted group is a group");
        session.Undo();

        // One group from several, and apart
        session.SelectMany(["card", "mute", "title"]);
        session.GroupSelection();
        Check(session.GroupOf("title").Count == 3, "a group and a layer become one group");
        using (var project = ProjectFile.Create(Path.Combine(dir, "Groups.studio.json"), session.Document))
            Check(Reopened(project, session).GroupOf("title").Count == 3, "group: kept in the project");
        session.Select("title");
        session.UngroupSelection();
        Check(session.GroupOf("card").Count == 1 && !session.CanUngroup && session.Document.Serialize() == before, "ungroup: from any of its layers, nothing stays in the file");
        session.SelectMany(["card", "mute"]);
        session.GroupSelection();
        session.Select("card");
        session.DeleteSelection();
        session.Select("mute");
        Check(!session.CanUngroup && !new LayerList(session).Rows().Any(row => row.Grouped), "a group of one is none");
        session.Undo();
        session.SetMode(EditorMode.Logic);
        session.Pick("mute");
        Check(session.Selected.Count == 1 && !session.CanGroup, "Logic takes one button");
        var bad = home.Snapshot();
        bad["layers"]![2]!["group"] = 5;
        Reject(() => Document.Read(bad.ToJsonString()), "a group that is not a key");
        Reject(() => home.GroupLayers(["mute"]), "a group of one layer");
    }
}
