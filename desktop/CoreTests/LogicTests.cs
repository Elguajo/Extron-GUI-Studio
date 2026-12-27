using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;

// Work in Logic with several buttons, a chosen arrow and the way through the screens (05-084)
internal static partial class Program
{
    static void CheckLogic(StudioDocument home)
    {
        // Home with three buttons more, a page and a popup
        var session = new EditorSession(home);
        foreach (int i in Enumerable.Range(0, 3)) session.AddLayer("button", new PixelRect(100 + 200 * i, 500, 160, 60));
        session.AddScreen(popup: false);
        string page = session.ActiveScreen;
        session.AddScreen(popup: true);
        string popup = session.ActiveScreen;
        var built = session.Document;
        string[] buttons = ["button-1", "button-2", "button-3"];

        session.SelectMany(["title", .. buttons]);
        Check(session.LinkSources.Count == 0 && !session.CanLink, "Design makes no links");
        session.SetMode(EditorMode.Logic);
        Check(session.LinkSources.SequenceEqual(buttons), "Logic: of what is selected the buttons can be linked");
        session.CreateLinks(session.LinkSources, page);
        Check(buttons.All(button => session.LinksFrom(button) is [{ Event: ControlEvent.Press, Action: StudioAction.Navigate } link] && link.Target == page) &&
            session.Selected.Count == 4 && session.Undo() && session.Document.Serialize() == built.Serialize() && session.Redo(), "three buttons linked at once: one undo step, the selection stays");
        var linked = session.Document;
        session.CreateLinks(buttons, page);
        Check(ReferenceEquals(session.Document, linked), "the same link again adds nothing");
        Reject(() => session.CreateLinks(["button-1", "title"], page), "no link from a label, and none from the button beside it");
        Check(ReferenceEquals(session.Document, linked), "a refused link leaves the document alone");
        Check(new InspectorModel(session).Read() is { Subject: InspectorSubject.Layers, HasBehavior: true, Behavior: [{ SourceName: not null, LinkKey: not null }, _, _] }, "the card lists what the selected buttons do");

        // An arrow let go in the empty
        session.Select("mute");
        string made = session.CreateLinksToNew(session.LinkSources, popup: true);
        Check(session.Screen(made) is { Kind: ScreenKind.Popup, Name: "Popup 2" } && session.LinksFrom("mute") is [{ Action: StudioAction.ShowPopup } shows] && shows.Target == made && session.Selection == "mute" &&
            session.Undo() && ReferenceEquals(session.Document, linked), "a new popup with the link to it is one undo step");
        made = session.CreateLinksToNew(["mute"], popup: false);
        Check(session.Screen(made).Kind == ScreenKind.Page && session.LinksFrom("mute") is [{ Action: StudioAction.Navigate }], "the same with a page");
        var single = new EditorSession(home);
        single.SetMode(EditorMode.Logic);
        made = single.CreateLinksToNew(["mute"], popup: false);
        Check(single.Screens.Count == 2 && single.LinksFrom("mute").Count == 1 && single.Undo() && single.Document.Serialize() == home.Serialize(), "in a project of one page too");

        // Copied from one button, given to others
        session.Undo();
        session.CreateLinks(["mute"], popup);
        session.EditLink(session.LinksFrom("mute")[0].Key, ControlEvent.Release, StudioAction.HidePopup);
        session.CreateLinks(["mute"], page);
        session.Select("mute");
        var set = session.SelectionLinks!;
        var before = session.Document;
        session.SelectMany(buttons);
        Check(session.SelectionLinks is null && session.CanTakeLinks(set), "links are copied from one button and given to several");
        session.GiveLinks(set);
        Check(buttons.All(button => session.LinksFrom(button) is [{ Action: StudioAction.Navigate }, { Event: ControlEvent.Release, Action: StudioAction.HidePopup } hides] && hides.Target == popup) &&
            session.Undo() && ReferenceEquals(session.Document, before), "given links keep their event and action, join those there and are one undo step");
        var other = new EditorSession(session.Document);
        other.SetMode(EditorMode.Logic);
        other.Select("mute");
        Check(!other.CanTakeLinks(set), "links are not given to another project");
        session.SetMode(EditorMode.Design);
        Check(!session.CanTakeLinks(set) && session.SelectionLinks is null, "Design neither copies nor gives links");
        session.SetMode(EditorMode.Logic);

        // One arrow
        string first = session.LinksFrom("mute")[0].Key, second = session.LinksFrom("mute")[1].Key;
        session.SelectLink(first);
        Check(session.SelectedLink == first && session.Selection == "mute" && session.LitLinks!.SetEquals([first]) && session.SelectionLinks!.Links.Count == 1, "a chosen arrow brings its button and stands out alone");
        session.DeleteSelectedLink();
        Check(session.LinksFrom("mute") is [{ } rest] && rest.Key == second && session.SelectedLink is null && session.Selection == "mute" && session.LitLinks!.SetEquals([second]) && session.Undo(), "Delete takes the arrow alone, the button stays selected");
        Check(session.SelectedLink == first, "undo brings the arrow back chosen");
        session.Select("mute");
        Check(session.SelectedLink is null, "a click on the button lets the arrow go");
        session.SelectLink(first);
        session.SelectMany(["mute"]);
        Check(session.SelectedLink is null, "a frame round the button too");
        session.DeleteSelectedLink();
        Check(ReferenceEquals(session.Document, before) || session.Document.Serialize() == before.Serialize(), "Delete without an arrow changes nothing");
        session.SelectLink(first);
        session.SetMode(EditorMode.Design);
        Check(session.SelectedLink is null && session.LitLinks is null, "Design has no chosen arrow");
        session.SetMode(EditorMode.Logic);

        // What stands out
        Check(session.LitLinks!.SetEquals([first, second]), "a selected button: its links");
        session.Select("title");
        Check(session.LitLinks is null, "a label has none: all links look alike");
        session.ShowScreen(page);
        Check(session.Selection is null && session.LitLinks!.Count == 4 && session.LitLinks.All(key => session.Document.Behavior!.Links.Single(link => link.Key == key).Target == page), "a clicked page: the links into it");
        session.ShowScreen("home");
        Check(session.LitLinks!.Count == 5, "and those out of it");
        session.Select(null);
        Check(session.LitLinks is null, "nothing chosen: all links look alike");
        CheckScreenMap(home);
        CheckFlow();
    }

    static void CheckScreenMap(StudioDocument home)
    {
        var audio = AudioSample();
        int across = audio.Size.Width + ScreenMap.Gap, down = audio.Size.Height + ScreenMap.Below;
        var session = new EditorSession(audio);
        Check(session.Places["home"] == new ScreenPlace(0, 0) && session.Places["audio"] == new ScreenPlace(across, 0) && session.Places["volume"] == new ScreenPlace(2 * across, 0), "map: a row until a screen is moved");
        Reject(() => session.PlaceScreen("volume", new(0, down)), "map: Design does not move screens");
        session.SetMode(EditorMode.Logic);
        session.PlaceScreen("volume", new(across, down));
        Check(session.Places["volume"] == new ScreenPlace(across, down) && session.Places["home"] == new ScreenPlace(0, 0) && session.Places["audio"] == new ScreenPlace(across, 0), "map: one screen moves, the others stay");
        var moved = session.Document;
        var reopened = StudioDocument.Read(moved.Serialize());
        Check(reopened.Serialize() == moved.Serialize() && new EditorSession(reopened).Places.SequenceEqual(session.Places) && Ids(reopened).SequenceEqual(Ids(audio)) && reopened.Behavior!.Links.SequenceEqual(audio.Behavior!.Links),
            "map: saved and opened again with the same places, IDs and links");
        Check(moved.ForPanel().Serialize() == audio.Serialize(), "map: a panel gets nothing of it");
        Check(session.Undo() && !session.CanUndo && session.Document.Serialize() == audio.Serialize() && session.Redo(), "map: a move is one undo step");
        session.PlaceScreen("volume", session.Places["volume"]);
        Check(ReferenceEquals(session.Document, moved), "map: a screen put where it stands changes nothing");
        session.PlaceScreen("volume", new(across + 100, 30));
        var beside = session.Places["volume"];
        Check(session.Places.Where(pair => pair.Key != "volume").All(pair => Math.Abs(pair.Value.X - beside.X) >= audio.Size.Width || Math.Abs(pair.Value.Y - beside.Y) >= audio.Size.Height), "map: a screen let go on another one stands beside it");
        session.SetMode(EditorMode.Design);
        session.AddScreen(popup: false);
        Check(session.Places[session.ActiveScreen].X >= session.Places.Where(pair => pair.Key != session.ActiveScreen).Max(pair => pair.Value.X) + across, "map: a new screen stands to the right of all");

        // Laid out by the links
        session = new EditorSession(audio);
        session.AddScreen(popup: false);
        string lone = session.ActiveScreen;
        session.SetMode(EditorMode.Logic);
        session.ArrangeScreens();
        Check(session.Places["home"].X == 0 && session.Places["audio"].X == across && session.Places["volume"] == session.Places["audio"] with { Y = session.Places["audio"].Y + down } &&
            session.Places[lone].Y > session.Places["volume"].Y, "map by links: the start page, the page it opens, the popup under it, what nothing opens below");
        Check(session.Places.Values.Distinct().Count() == 4 && session.Undo() && session.Redo(), "map by links: no two in one place, one undo step");
        var laid = session.Document;
        session.ArrangeScreens();
        Check(ReferenceEquals(session.Document, laid), "map by links: the second time changes nothing");
        var single = new EditorSession(home);
        single.SetMode(EditorMode.Logic);
        single.ArrangeScreens();
        Check(ReferenceEquals(single.Document, home) && single.Places["home"] == new ScreenPlace(0, 0), "map: a project of one page stays as it is");

        Check(Asked(audio, $$"""[{"op":"placeScreen","screen":"volume","x":{{across}},"y":{{down}}}]""").Serialize() == moved.Serialize(), "map: an agent places a screen as the editor does");
        Check(Asked(session.Document, """[{"op":"arrangeScreens"}]""").Serialize() == laid.Serialize() &&
            Editor.Core.Agent.StudioCommands.Describe(audio, moved) is [{ } told] && (string)told["change"]! == "screenMoved", "map: and lays them out; the answer names what moved");
        Reject(() => audio.PlaceScreen("nowhere", 0, 0), "map: an unknown screen");
        foreach (string place in new[] { "[1]", "[1,\"2\"]", "7", "[2000000,0]", "null" })
            Reject(() => StudioDocument.Read(moved.Serialize().Replace($"\"place\":[{across},{down}]", $"\"place\":{place}")), $"map: a file with the place {place}");
    }

    static void CheckFlow()
    {
        static IEnumerable<string> Told(StudioDocument document) => document.Flow().Problems.Select(item => $"{item.Key} {item.Problem}");
        var audio = AudioSample();
        Check(Told(audio).SequenceEqual(["audio NoWayOut"]), "flow: a page whose popup only closes is a dead end");
        Check(!Told(AudioWithWayBack()).Any(), "flow: a way on through the popup is enough");
        var page = audio.AddPage("Lost");
        Check(Told(page.Document).SequenceEqual(["audio NoWayOut", $"{page.Key} NoWayIn"]), "flow: a page nothing leads to is told once, not as a dead end too");
        var held = audio.RemoveLink(audio.Behavior!.Links.First(link => link.Action == StudioAction.HidePopup).Key);
        Check(Told(held).SequenceEqual(["audio NoWayOut", "volume NoWayOut"]), "flow: a popup no button closes");
        Check(!Told(audio.WithLinks([])).Any(), "flow: nothing is said of a project without links, its program runs it");

        var session = new EditorSession(held.DuplicateLayer("open-audio").Document);
        var line = new StatusModel(session);
        var read = line.Read();
        Check(read.Problems.Select(problem => problem.Kind).SequenceEqual([ProblemKind.NoWayOut, ProblemKind.NoWayOut]) && read is { Errors: 0, Warnings: 2 } &&
            Editor.Core.Agent.StudioCommands.Check(session.Document).Select(issue => (string?)issue!["screen"]).SequenceEqual(read.Problems.Select(problem => problem.Screen)), "status: the window and the agent tell the same dead ends");
        line.Show(read.Problems[1]);
        Check(session.ActiveScreen == "volume" && session.Selection is null, "status: a click on it shows the screen");
        Check(line.Idle() is [{ Screen: "volume", Buttons: ["close-volume"] } idle] && read.Warnings == 2, "status: a button without a link is told apart and not counted");
        line.Show(line.Idle()[0]);
        Check(session.Selected.SequenceEqual(["close-volume"]), "status: a click there selects those buttons");
    }
}
