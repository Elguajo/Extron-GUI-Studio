using System.IO;
using System.Text.Json.Nodes;
using Extron.Studio.Core;
using Extron.Studio.Core.Agent;
using Extron.Studio.Core.Panels;

// 05-008, step 7: the editor's panels without a window. After every action, undo and reopen a panel says what the
// document's own JSON says.
internal static partial class Program
{
    static void CheckPanels(string dir)
    {
        string file = Path.Combine(dir, "Panels.studio.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json"), file);
        using var project = ProjectFile.Open(file);
        var sample = project.Saved;
        CheckLayerList(project, sample);
        CheckScreenList(project, sample);
        CheckInspector(project, sample);
        CheckTabRow();
        CheckHomePage();
        CheckBlank();
        CheckOwnSize();
    }

    // 05-054: a new project before its touch panel is chosen
    static void CheckBlank()
    {
        var session = EditorSession.Empty();
        int told = 0;
        session.Changed += () => told++;
        Check(session.Blank && !session.CanEdit && !session.CanUndo && !session.CanRedo && !session.Edited && new ScreenList(session).Rows().Count == 0 &&
            new LayerList(session).Rows().Count == 0 && !new InspectorModel(session).Shown && !new ControlBarModel(session).Shows("kinds"), "blank: nothing to show or edit");
        session.SetMode(EditorMode.Logic);
        session.StartTry();
        Check(session.Mode == EditorMode.Design && !session.Trying && !session.Undo() && !session.Redo() && told == 0, "blank: no Logic, no Try, no history");
        Reject(() => session.AddScreen(false), "blank: a page needs a panel");
        Reject(() => session.Settle("Room"), "blank: there is nothing to save");
        Reject(() => session.ChoosePanel("tlp-pro-999", "Room"), "blank: an unknown panel");
        Check(session.Blank, "blank: a refused panel changes nothing");
        session.ChoosePanel("tlp-pro-300m-portrait", "New");
        Check(!session.Blank && session.CanEdit && session.CanUndo && !session.Edited && session.Size == new PanelSize(320, 480) && told == 1, "blank: the panel makes it a project");
        Reject(() => session.ChoosePanel("tlp-pro-1025m", "New"), "blank: the panel is chosen once");
        session.AddScreen(false);
        session.SetMode(EditorMode.Logic);
        Check(session.Edited && session.Undo() && !session.Edited && !session.Blank && session.Undo() && session.Blank && session.Mode == EditorMode.Design && !session.Undo(), "blank: undo goes back to the empty canvas, in Design");
        Check(session.Redo() && !session.Blank && session.Screens.Count == 1 && session.Redo() && session.Screens.Count == 2 && !session.Redo(), "blank: redo brings the panel, then the page");
        session.Undo();
        session.Settle("Room");
        Check(session.Document.Name == "Room" && !session.Edited && !session.CanUndo && session.Redo() && session.Document.Name == "Room" && session.Undo() && session.Document.Name == "Room" && !session.Undo() && !session.Blank, "blank: a saved project has its name in every step and no way back");
    }

    // 05-054: a canvas drawn at any size, its touch panel later
    static void CheckOwnSize()
    {
        var session = EditorSession.Empty();
        Reject(() => session.ChooseCanvas(new(0, 100), "Room"), "own size: an empty canvas");
        Check(session.Blank, "own size: a refused one changes nothing");
        session.ChooseCanvas(new(900, 500), "Room");
        Check(!session.Blank && session.Size == new PanelSize(900, 500) && session.Document.Profile is null && !session.Edited && session.CanUndo, "own size: the project has it");
        string key = session.AddLayer("button", new PixelRect(700, 400, 120, 42));
        Check(new StatusModel(session).Read().Problems.Count == 0, "own size: the edge is the canvas's");
        session.Select(null);
        var card = new InspectorModel(session);
        card.Apply(card.Begin(EditorSession.CanvasWidth, "900")!, "760");
        Check(session.Size == new PanelSize(760, 500) && new StatusModel(session).Read() is { Warnings: 1 } && session.Undo() && session.Size.Width == 900, "own size: the width is a field, one step back; what no longer fits is a warning");
        Reject(() => card.Apply(card.Begin(EditorSession.CanvasHeight, "500")!, "tall"), "own size: a height in words");
        Reject(() => card.Apply(card.Begin(EditorSession.CanvasHeight, "500")!, "10001"), "own size: a height too large");
        session.SetPanel("tlp-pro-1025m");
        Check(session.Document.Profile == "tlp-pro-1025m" && session.Size.Width == 1280 && session.RectOf(key) == new PixelRect(700, 400, 120, 42), "own size: a touch panel takes it over, the controls stay");
        Reject(() => session.SetPanel("tlp-pro-300m-portrait"), "own size: a touch panel is not changed");
        Reject(() => session.EditProperty(session.ActiveScreen, EditorSession.CanvasWidth, "500", true), "own size: a touch panel's size is its own");
        Check(session.Undo() && session.Document.Profile is null && session.Undo() && session.Undo() && session.Blank && session.Redo() && session.Size == new PanelSize(900, 500), "own size: undo leads back to the empty canvas");

        // The agent's operations
        var drawn = StudioDocument.Create(new PanelSize(900, 500), "Room");
        var (document, _) = StudioCommands.ApplyAll(drawn, new JsonArray(new JsonObject { ["op"] = "setCanvasSize", ["width"] = 400, ["height"] = 300 }));
        var overview = StudioCommands.Overview(document);
        Check(document.Size == new PanelSize(400, 300) && overview["profile"] is null && overview["schema"]!.GetValue<string>() == "extron-studio/3" &&
            StudioCommands.ApplyAll(document, new JsonArray(new JsonObject { ["op"] = "setPanel", ["profile"] = "tlp-pro-300m-portrait" })).Document.Profile == "tlp-pro-300m-portrait", "own size: the agent sees and changes it");
        Reject(() => StudioCommands.ApplyAll(StudioDocument.Create("tlp-pro-1025m", "Room"), new JsonArray(new JsonObject { ["op"] = "setCanvasSize", ["width"] = 400, ["height"] = 300 })), "own size: the agent keeps a touch panel's size");
    }

    // 05-054: the project tabs
    // 05-074
    static void CheckHomePage()
    {
        var now = new DateTime(2026, 12, 25, 9, 0, 0);
        (AgoUnit, int) Ago(double hours) => HomePage.Ago(now.AddHours(-hours), now);
        Check(Ago(-5) == (AgoUnit.Now, 0) && Ago(0.01) == (AgoUnit.Now, 0) && Ago(0.5) == (AgoUnit.Minutes, 30) && Ago(3.5) == (AgoUnit.Hours, 3), "home page: edited minutes and hours ago, a clock ahead is now");
        Check(Ago(9.5) == (AgoUnit.Yesterday, 1) && Ago(33) == (AgoUnit.Yesterday, 1) && Ago(33.5) == (AgoUnit.Days, 2) && Ago(6 * 24) == (AgoUnit.Days, 6) && Ago(7 * 24).Item1 == AgoUnit.Date,
            "home page: yesterday is a day of the calendar, after a week comes the date");
        Check(HomePage.Ago(now.Date.AddMinutes(-10), now.Date.AddMinutes(10)) == (AgoUnit.Minutes, 20), "home page: minutes go on past midnight");
        string[] files = [@"C:\Hilton\Lobby.sgdl", @"C:\Hilton\Hall audio.sgdl", @"D:\Office\Hall.sgdl", @"c:\hilton\lobby.sgdl"];
        Check(HomePage.Find("hall", files).Count == 2 && HomePage.Find("hall  hilton", files) is [@"C:\Hilton\Hall audio.sgdl"] && HomePage.Find("hilton", files).Count == 2 && HomePage.Find("bar", files).Count == 0 && HomePage.Find(" ", files).Count == 0,
            "home page: every word is looked for in the name and the folder, a file is found once");
        var kept = HomePage.Remember(Enumerable.Range(0, 30).Select(i => $"{i}.sgdl"), "7.SGDL");
        Check(kept.Count == HomePage.Kept && kept[0] == "7.SGDL" && kept.Count(one => one.Equals("7.sgdl", StringComparison.OrdinalIgnoreCase)) == 1, "home page: the project opened now comes first, once, and the list has its end");
        (string Name, DateTime? Edited)[] rooms = [("Room 10", now), ("room 2", now.AddDays(1)), ("Bar", null), ("Room 1", now)];
        string Order(HomeSort sort) => string.Join(", ", HomePage.Arrange(rooms, sort, one => one.Name, one => one.Edited).Select(one => one.Name));
        Check(Order(HomeSort.Opened) == "Room 10, room 2, Bar, Room 1" && Order(HomeSort.Edited) == "room 2, Room 10, Room 1, Bar" && Order(HomeSort.Name) == "Bar, Room 1, room 2, Room 10",
            "home page: sorted as opened, by the time of the edit and by the name with its numbers");
        Check(HomePage.Columns(100) == 1 && HomePage.Columns(767) == 2 && HomePage.Columns(768) == 3 && HomePage.Columns(double.PositiveInfinity) == 1, "home page: as many cards in a row as fit");
    }

    static void CheckTabRow()
    {
        Check(TabRow.Widths(1, 800) == (200, 200) && TabRow.Widths(5, 800) == (160, 160), "tab row: the same width for all, less once the room is short");
        Check(TabRow.Widths(9, 400) == (35, 120) && TabRow.Widths(3, 100) == (0, 100) && TabRow.Widths(1, -5) == (0, 0), "tab row: the shown one keeps its name, the row never leaves its room");
        Check(TabRow.After(0, 2) == 0 && TabRow.After(2, 2) == 1 && TabRow.After(0, 0) == -1, "tab row: the next tab is shown after a closed one, at the end the one before");
        double[] widths = [100, 100, 100];
        Check(TabRow.Place(widths, 0, 149) == 0 && TabRow.Place(widths, 0, 151) == 1 && TabRow.Place(widths, 0, 900) == 2 && TabRow.Place(widths, 2, 151) == 2 &&
            TabRow.Place(widths, 2, 149) == 1 && TabRow.Place(widths, 2, -9) == 0, "tab row: a dragged tab changes places past its neighbour's middle");
    }

    static EditorSession Reopened(ProjectFile project, EditorSession session)
    {
        project.Save(session.Document);
        using var copy = ProjectFile.Open(project.Path);
        return new EditorSession(copy.Saved);
    }

    static void CheckInspector(ProjectFile project, StudioDocument sample)
    {
        var session = new EditorSession(sample);
        var card = new InspectorModel(session);
        // What the card says of the selection against the document's own record
        static bool Matches(InspectorModel panel, EditorSession s)
        {
            var state = panel.Read();
            var data = s.Document.Snapshot();
            var screens = data["pages"]!.AsArray().Concat(data["popups"]!.AsArray()).Append(data["offline"]).ToList();
            var screen = screens.Single(n => (string)n!["page"]!["key"]! == s.ActiveScreen)!;
            if (!JsonNode.DeepEquals(state.Screen.Page, screen["page"])) return false;
            var layers = screen["layers"]!.AsArray().Where(l => s.Selected.Contains((string)l!["key"]!)).ToList();
            var links = data["links"]!.AsArray();
            string Name(JsonNode? key) => (string)screens.Single(n => (string)n!["page"]!["key"]! == (string)key!)!["page"]!["name"]!;
            return state.Subject switch
            {
                InspectorSubject.Layer => layers.Count == 1 && JsonNode.DeepEquals(state.Layer!.Data, layers[0]) &&
                    state.HasBehavior == ((string)layers[0]!["kind"]! == "button") &&
                    state.Behavior.Select(b => (b.LinkKey, b.Step.Target)).SequenceEqual(links.Where(l => (string)l!["source"]! == state.Layer.Key)
                        .Select(l => ((string?)l!["key"], Name(l["target"])))),
                InspectorSubject.Layers => layers.Count == state.Count && state.Layer is null && !state.HasBehavior && !state.CanRename,
                _ => layers.Count == 0 && state.Start == (s.ActiveScreen == (string)data["startPage"]!) &&
                    state.Behavior.Select(b => b.Source).SequenceEqual(links.Where(l => (string)l!["target"]! == s.ActiveScreen).Select(l => (string?)l!["source"]))
            };
        }

        Check(Matches(card, session) && card.Read() is { Subject: InspectorSubject.Screen, Start: true, Hint: BehaviorHint.StartOpensFirst, CanRename: true } &&
            card is { Shown: true, ShowsProperties: true, ShowsCode: false }, "inspector: with nothing selected, the start page");
        session.ShowScreen("volume");
        Check(Matches(card, session) && card.Read() is { Hint: BehaviorHint.SelectsSource, Behavior: [{ Source: "open-volume", SourceName: "Громкость", LinkKey: null }, _] },
            "inspector: a popup lists the buttons that show and hide it");
        session.Select("open-audio");
        bool layer = Matches(card, session) && card.Read() is { Hint: BehaviorHint.OpensLogic, Behavior: [{ LinkKey: "to-audio", Source: null }] };

        // A field: only a changed text is an edit, a refused one changes nothing, another selection drops it
        var width = card.Begin("W", "172")!;
        card.Apply(width, "172");
        bool still = !session.CanUndo;
        card.Apply(width, "200");
        bool wide = session.RectOf("open-audio").Width == 200 && Matches(card, session);
        Reject(() => card.Apply(card.Begin("states.normal.fill", "#284266")!, "red"), "inspector: a field with a bad colour");
        var name = card.Begin("name", "Аудио")!;
        bool held = card.Holds(name);
        card.Apply(name, "Sound");
        session.Select(null);
        Check(layer && still && wide && held && !card.Holds(name) && session.Layer("open-audio")!.Name == "Sound",
            "inspector: a button's fields are written to the document once, and only while it has the card");
        var page = card.Begin("name", "Home")!;
        card.Apply(page, "Lobby");
        Check(page.Screen && session.Screen("home").Name == "Lobby" && Matches(card, session), "inspector: with nothing selected a field belongs to the screen");
        string label = session.AddLayer("label", new PixelRect(1, 2, 30, 40));
        bool plain = Matches(card, session) && card.Read() is { HasBehavior: false, Behavior.Count: 0 };
        session.SelectMany([label, "open-audio"]);
        Check(plain && Matches(card, session) && card.Read() is { Subject: InspectorSubject.Layers, Count: 2 } state && state.Bounds == session.SelectionBounds,
            "inspector: a label has no behaviour; two layers show their count and frame");
        var again = Reopened(project, session);
        var fresh = new InspectorModel(again);
        again.Select("open-audio");
        session.Select("open-audio");
        Check(Matches(fresh, again) && JsonNode.DeepEquals(fresh.Read().Layer!.Data, card.Read().Layer!.Data), "inspector: the same after save and reopen");
        while (session.Undo()) if (!Matches(card, session)) throw new Exception("the inspector lost the document after an undo");
        Check(Matches(card, session) && card.Read() is { Layer.Name: "Аудио", Bounds.Width: 172 }, "inspector: follows every undo back to the opened file");

        session.SetMode(EditorMode.Logic);
        bool logic = card is { ShowsProperties: false, ShowsCode: true } && card.Read() is { CanRename: false, Hint: BehaviorHint.None } && card.Begin("W", "172") is null &&
            card.ActionsFor("to-audio").Count == 0 && card.ActionsFor("show-volume").SequenceEqual([StudioAction.ShowPopup, StudioAction.HidePopup]);
        session.StartTry();
        bool hidden = !card.Shown;
        session.StopTry();
        Check(logic && hidden && card.Shown, "inspector: Logic shows the record and the link's actions, Try only the head");
    }

    static void CheckScreenList(ProjectFile project, StudioDocument sample)
    {
        var session = new EditorSession(sample);
        var tree = new ScreenList(session);
        // The document's pages, its popups under the group and the Offline Page when it is on
        static bool Matches(ScreenList panel, EditorSession s)
        {
            var data = s.Document.Snapshot();
            (string?, string, string, int, bool) Row(JsonNode? n, string kind, int level = 0) =>
                ((string?)n!["page"]!["key"], (string)n["page"]!["name"]!, kind, level, (string)n["page"]!["key"]! == s.ActiveScreen);
            var expected = data["pages"]!.AsArray().Select(n => Row(n, (string)n!["page"]!["key"]! == (string)data["startPage"]! ? "start" : "page")).ToList();
            if (data["popups"]!.AsArray() is { Count: > 0 } popups)
            {
                expected.Add((null, "Popup", "popups", 0, false));
                if (panel.PopupsOpen) expected.AddRange(popups.Select(n => Row(n, "popup", 1)));
            }
            if ((bool)data["offline"]!["enabled"]!) expected.Add(Row(data["offline"], "offline"));
            return panel.Rows().Select(r => (r.Key, r.Name, r.Kind, r.Level, r.Selected)).SequenceEqual(expected);
        }

        Check(Matches(tree, session) && tree.Rows().Select(r => r.Kind).SequenceEqual(["start", "page", "popups", "popup"]) &&
            !tree.CanStart("home") && tree.CanStart("audio") && !tree.CanStart("volume") && !tree.OfflineOn,
            "screen list: the start page, a page, the popup in its group; only another page can start");
        var shown = tree.Rows();
        session.ShowScreen("audio");
        Check(ReferenceEquals(shown, tree.Rows()) && shown.Single(r => r.Selected).Key == "audio", "screen list: going to a screen keeps the rows");
        tree.TogglePopups();
        bool folded = Matches(tree, session) && tree.Rows()[^1] is { Kind: "popups", Open: false };
        bool handedOn = !new ScreenList(session, tree.PopupsOpen).PopupsOpen;
        session.Changed += Seen;
        bool openInTime = false;
        void Seen() => openInTime = tree.Rows().Any(r => r.Key == "popup-1" && r.Selected);
        tree.Add(popup: true);
        session.Changed -= Seen;
        Check(folded && handedOn && openInTime && tree.PopupsOpen && Matches(tree, session), "screen list: a folded group opens for a new popup");

        tree.Add(popup: false);
        string page = session.ActiveScreen;
        session.SetStartPage();
        session.EditProperty(page, "name", "Lobby", screen: true);
        session.ToggleOfflinePage();
        Check(Matches(tree, session) && tree.OfflineOn && tree.Rows().Single(r => r.Kind == "start").Name == "Lobby" &&
            tree.CanRename(page) && !tree.CanRename(tree.Rows()[^1].Key!), "screen list: a new start page, its name and the Offline Page");
        var again = Reopened(project, session);
        var fresh = new ScreenList(again);
        again.ShowScreen(page);
        Check(Matches(fresh, again) && fresh.Rows().Select(r => (r.Key, r.Name, r.Kind)).SequenceEqual(tree.Rows().Select(r => (r.Key, r.Name, r.Kind))),
            "screen list: the same after save and reopen");
        while (session.Undo()) if (!Matches(tree, session)) throw new Exception("the screen list lost the document after an undo");
        Check(Matches(tree, session) && tree.Rows().Count == 4, "screen list: follows every undo back to the opened file");
        session.SetMode(EditorMode.Logic);
        Check(!tree.CanStart("audio") && !tree.CanRename("audio"), "screen list: Logic changes no screens");

        var single = new ScreenList(new EditorSession(StudioDocument.Read(ReadHome())));
        Check(single.Rows().Single() is { Key: "home", Kind: "start", Selected: true }, "screen list: the single page of a Studio/1 project starts the panel");
    }

    static void CheckLayerList(ProjectFile project, StudioDocument sample)
    {
        var session = new EditorSession(sample);
        var list = new LayerList(session);
        // The document's layers of the screen shown, front first, with their names and kinds
        bool Matches(LayerList panel, EditorSession s)
        {
            var screen = s.Document.Snapshot()["pages"]!.AsArray().Concat(s.Document.Snapshot()["popups"]!.AsArray())
                .Single(n => (string)n!["page"]!["key"]! == s.ActiveScreen)!;
            return panel.Title == (string)screen["page"]!["name"]! && panel.Rows().Select(row => (row.Key, row.Name, row.Kind, row.Selected)).SequenceEqual(
                screen["layers"]!.AsArray().Reverse().Select(l => ((string?)l!["key"], (string)l["name"]!, (string)l["kind"]!, s.Selected.Contains((string)l["key"]!))));
        }

        string label = session.AddLayer("label", new PixelRect(10, 10, 200, 40)), shape = session.AddLayer("shape", new PixelRect(10, 60, 200, 40));
        Check(Matches(list, session) && list.Rows().Select(r => r.Key).SequenceEqual([shape, label, "open-audio"]) && list.Rows()[0].Selected,
            "layer list: new layers come on top, the last one selected");
        var shown = list.Rows();
        int told = 0;
        shown[2].PropertyChanged += (_, _) => told++;
        session.Select("open-audio");
        session.Nudge(5, 5);
        Check(ReferenceEquals(shown, list.Rows()) && told == 1 && shown[2].Selected && !shown[0].Selected,
            "layer list: a selection and a move keep its rows and change the highlights");

        list.Pick(shape, range: true);
        bool range = session.Selected.SequenceEqual([label, shape, "open-audio"]);
        list.Pick(label, toggle: true);
        bool without = session.Selected.Count == 2 && !session.IsSelected(label);
        list.Hold(shape);
        bool held = session.Selected.Count == 2 && !list.CanRename;
        list.Hold(label);
        Check(range && without && held && session.Selected.SequenceEqual([label]) && list.CanRename && Matches(list, session),
            "layer list: range, toggle and the menu's row");

        session.EditProperty(label, "name", "Caption");
        session.ReorderSelection(up: true);
        bool edited = Matches(list, session) && list.Rows()[0].Name == "Caption" && !ReferenceEquals(shown, list.Rows());
        session.DeleteSelection();
        bool deleted = Matches(list, session) && list.Rows().Count == 2;
        session.Undo();
        session.Undo();
        session.Undo();
        Check(edited && deleted && Matches(list, session) && list.Rows().Select(r => r.Name).SequenceEqual(["Shape 1", "Label 1", "Аудио"]),
            "layer list: rename, reorder, delete and three undos follow the document");
        session.ShowScreen("volume");
        Check(Matches(list, session) && list.Rows().Single().Key == "close-volume", "layer list: another screen");
        session.ShowScreen("home");
        var again = Reopened(project, session);
        var fresh = new LayerList(again);
        Check(Matches(fresh, again) && fresh.Rows().Select(r => (r.Key, r.Name)).SequenceEqual(list.Rows().Select(r => (r.Key, r.Name))),
            "layer list: the same after save and reopen");
        session.SetMode(EditorMode.Logic);
        list.Pick(label);
        list.Pick(shape, range: true);
        Check(session.Selected.SequenceEqual([shape]) && !list.CanRename, "layer list: Logic selects one layer");
    }
}
