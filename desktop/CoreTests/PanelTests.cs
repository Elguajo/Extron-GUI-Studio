using System.IO;
using System.Text.Json.Nodes;
using Extron.Studio.Core;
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
