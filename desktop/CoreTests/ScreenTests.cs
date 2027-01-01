using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Agent;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;

// 05-134: a page or popup deleted with its links, copied and put elsewhere in the list
internal static partial class Program
{
    static void CheckScreens()
    {
        var audio = Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json")));
        static string Keys(EditorSession s) => string.Join(" ", s.Screens.Select(screen => screen.Key));
        static string Links(Document d) => string.Join(" ", d.Behavior!.Links.Select(link => $"{link.Source}>{link.Target}"));
        string before = audio.Serialize();
        var links = audio.Behavior!.Links;

        // ---------- Deleted ----------
        var session = new EditorSession(audio);
        string order = Keys(session);
        session.ShowScreen("audio");
        var own = session.Screen("audio").Layers.Select(layer => layer.Key).ToHashSet();
        int lost = links.Count(link => link.Target == "audio" || own.Contains(link.Source));
        Check(lost > 1 && session.DeleteScreen("audio") == lost && !Keys(session).Split(' ').Contains("audio") && session.Document.Behavior!.Issues.Count == 0 &&
            session.Document.Behavior.Links.Count == links.Count - lost && session.ActiveScreen == "home", "screen deleted: its links and those that lead to it go with it, they are counted");
        session.StartTry();
        Check(session.Trying, "screen deleted: Try still starts");
        session.SetMode(EditorMode.Design);
        Check(session.Undo() && !session.CanUndo && session.Document.Serialize() == before && Keys(session) == order, "screen deleted: one undo brings back the screen and all the links");

        var popup = new EditorSession(audio);
        popup.ShowScreen("volume");
        popup.DeleteScreen("volume");
        Check(popup.ActiveScreen == popup.StartPage && !popup.Document.Behavior!.Links.Any(link => link.Target == "volume") && popup.Document.Behavior.Issues.Count == 0, "popup deleted: the links that show it go, the start page is shown");
        var other = new EditorSession(audio);
        other.Select("open-audio");
        other.DeleteScreen("volume");
        Check(other.Selection == "open-audio" && other.ActiveScreen == "home", "screen deleted: another screen keeps its selection");

        session.DeleteScreen("home");
        Check(session.StartPage == "audio" && session.ActiveScreen == "audio" && !session.CanDeleteScreen("audio") && session.CanDeleteScreen("volume"), "start page deleted: the first page left starts, the last one stays");
        string last = session.Document.Serialize();
        Reject(() => session.DeleteScreen("audio"), "the last page deleted");
        Check(session.Document.Serialize() == last && session.Undo() && session.StartPage == "home", "start page deleted: undo brings it back as the start page");
        session.SetMode(EditorMode.Logic);
        Check(!session.CanDeleteScreen("audio") && !session.CanCopyScreen("audio"), "screens are deleted and copied in Design only");

        // ---------- Copied ----------
        foreach (string key in new[] { "home", "volume" })
        {
            var copy = new EditorSession(audio);
            var original = copy.Screen(key);
            string made = copy.DuplicateScreen(key);
            var twin = copy.Screen(made);
            var list = Keys(copy).Split(' ').ToList();
            Check(list.IndexOf(made) == list.IndexOf(key) + 1 && copy.ActiveScreen == made && twin.Kind == original.Kind && twin.Name == original.Name + " copy" &&
                twin.Layers.Select(layer => (layer.Kind, layer.Name, layer.Rect)).SequenceEqual(original.Layers.Select(layer => (layer.Kind, layer.Name, layer.Rect))), $"copy of {key}: right after it, with the same layers in their places");
            var all = copy.Document.Snapshot();
            var numbers = new[] { "pages", "popups" }.SelectMany(name => all[name]!.AsArray()).SelectMany(screen => screen!["layers"]!.AsArray().Prepend(screen["page"]))
                .SelectMany(element => element![Integrations.Field] is JsonObject vendors ? vendors.SelectMany(vendor => vendor.Value?["ids"] is JsonObject ids ? ids.Select(id => $"{vendor.Key} {id.Key} {id.Value}") : []) : []).ToList();
            Check(numbers.Distinct().Count() == numbers.Count, $"copy of {key}: no number twice ({numbers.Count})");
            var now = copy.Document.Behavior!;
            var from = original.Layers.Select(layer => layer.Key).ToList();
            var to = twin.Layers.Select(layer => layer.Key).ToList();
            var expected = links.Where(link => from.Contains(link.Source)).Select(link => (to[from.IndexOf(link.Source)], link.Event, link.Action, link.Target == key ? made : link.Target));
            Check(now.Links.Take(links.Count).SequenceEqual(links) && now.Links.Skip(links.Count).Select(link => (link.Source, link.Event, link.Action, link.Target)).SequenceEqual(expected) && now.Links.Count > links.Count,
                $"copy of {key}: its buttons do the same, a popup's close button closes the copy, links to the original stay: {Links(copy.Document)}");
            Check(copy.DuplicateScreen(key) is var third && copy.Screen(third).Name == original.Name + " copy 2" && copy.Undo() && copy.Undo() && !copy.CanUndo && copy.Document.Serialize() == before, $"copy of {key}: a second one gets another name, one undo each");
        }
        // Groups and locks; a map laid out by hand
        var kept = new EditorSession(audio);
        string one = kept.AddLayer("label", new(10, 10, 50, 20)), two = kept.AddLayer("label", new(10, 40, 50, 20));
        kept.SelectMany([one, two]);
        kept.GroupSelection();
        kept.Lock([one], true);
        string screen = kept.DuplicateScreen("home");
        var pair = kept.Screen(screen).Layers.Where(layer => layer.Group is not null).ToList();
        Check(pair.Count == 2 && pair[0].Group == pair[1].Group && pair[0].Group != kept.Layer(one)!.Group && pair.Count(layer => layer.Locked) == 1, "copy of a page: its groups are its own, locks stay");
        var laid = audio.PlaceScreen("home", 5000, 3000);
        var places = laid.ScreenPlaces();
        var beside = laid.DuplicateScreen("home");
        var after = beside.Document.ScreenPlaces();
        Check(places.All(pair => after[pair.Key] == pair.Value) && after[beside.Key] == new ScreenPlace(5000 + laid.Size.Width + ScreenMap.Gap, 3000), "copy of a page on a map laid out by hand stands beside it, the others stay");

        // ---------- Another place in the list ----------
        var sorted = new EditorSession(audio);
        sorted.AddScreen(popup: false);
        sorted.AddScreen(popup: true);
        string page = sorted.Screens.Where(s => s.Kind == ScreenKind.Page).Last().Key, second = sorted.ActiveScreen, start = sorted.Document.Serialize();
        var rows = new ScreenList(sorted);
        Check(Keys(sorted) == $"home audio {page} volume {second}", "screen order: as they were added");
        rows.Drop(page, 0);
        Check(Keys(sorted) == $"{page} home audio volume {second}" && sorted.StartPage == "home" && sorted.Document.Behavior!.Links.SequenceEqual(links) && sorted.ActiveScreen == second, "screen order: a page goes first, the start page and the links stay");
        Check(sorted.Screen("home").Layers.Any(layer => layer.Key == "open-audio") && sorted.Undo() && sorted.Document.Serialize() == start, "screen order: each keeps its layers, one undo");
        rows.Drop("home", 2);
        Check(Keys(sorted) == $"audio home {page} volume {second}", "screen order: down, into the gap the line shows");
        rows.Drop("home", 99);
        Check(Keys(sorted) == $"audio {page} home volume {second}", "screen order: a page let go among the popups is the last page");
        rows.Drop(second, 0);
        Check(Keys(sorted) == $"audio {page} home {second} volume", "screen order: a popup stays among the popups");
        sorted.Undo(); sorted.Undo(); sorted.Undo();
        string undone = sorted.Document.Serialize();
        rows.Drop("home", 0);
        rows.Drop("home", 1);
        Check(undone == start && sorted.Document.Serialize() == start, "screen order: its own place changes nothing");

        // ---------- An agent ----------
        JsonArray Ops(string text) => JsonNode.Parse(text)!.AsArray();
        var (left, results) = EditorCommands.ApplyAll(audio, Ops("""[{"op":"deleteScreen","screen":"audio"}]"""));
        var changes = EditorCommands.Describe(audio, left).Select(change => change!["change"]!.GetValue<string>()).ToList();
        Check(results[0]!["links"]!.GetValue<int>() == lost && changes.Count(change => change == "linkRemoved") == lost && changes.Contains("screenRemoved") && !changes.Contains("screensReordered"), "agent: told how many links went with the screen");
        var (moved, _) = EditorCommands.ApplyAll(audio, Ops("""[{"op":"reorderScreen","screen":"audio","index":0}]"""));
        Check(EditorCommands.Describe(audio, moved).Select(change => change!["change"]!.GetValue<string>()).SequenceEqual(["screensReordered"]), "agent: told of the new order");
        foreach (string bad in new[] { """[{"op":"deleteScreen","screen":"home"},{"op":"deleteScreen","screen":"audio"}]""", """[{"op":"deleteScreen","screen":"open-audio"}]""", """[{"op":"duplicateScreen","screen":"hall"}]""",
            """[{"op":"reorderScreen","screen":"audio","index":2}]""", """[{"op":"reorderScreen","screen":"audio","index":-1}]""" })
            Reject(() => EditorCommands.ApplyAll(audio, Ops(bad)), $"agent: {bad}");
        Check(audio.Serialize() == before, "screens: the document they began with is untouched");
    }
}
