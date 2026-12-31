using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;

// 05-122: the search over the lists of the left panel, without a window
internal static partial class Program
{
    static void CheckLayerSearch(Document sample)
    {
        var session = new EditorSession(sample);
        string first = session.AddLayer("label", new PixelRect(10, 10, 200, 40)), second = session.AddLayer("label", new PixelRect(10, 60, 200, 40));
        session.EditProperty(first, "name", "Volume title");
        session.EditProperty(second, "name", "Subtitle");
        session.EditProperty(second, "text", "The volume of the hall");
        session.Select(null);
        var search = new LayerSearch(session);
        // Heads as "[name count]", results by their key, the current one with a star
        string Look() => string.Join(" ", search.Rows().Select(row => row.Head ? $"[{row.Text} {row.Count}]" : (row == search.Current ? "*" : "") + (row.Layer ?? row.Screen)));
        static string Said(IReadOnlyList<FoundPart> parts) => string.Concat(parts.Select(part => part.Match ? $"<{part.Text}>" : part.Text));

        Check(Look() == "" && search.Total == 0 && !search.Step(1) && session.Selection is null, "layer search: nothing before the first letter");
        search.Text = "volume";
        Check(Look() == $"[ 1] *volume [Home 2] {second} {first}" && search.Total == 3 && session.Selection is null && session.ActiveScreen == "home",
            $"layer search: screens of the project, then layers of the screen shown, front first; nothing is chosen yet ({Look()})");
        var rows = search.Rows();
        Check(Said(rows[1].Name) == "<Volume>" && Said(rows[3].Name) == "Subtitle" && Said(rows[3].Note) == "The <volume> of the hall" && Said(rows[4].Name) == "<Volume> title" && rows[4].Note.Count == 0,
            "layer search: the found part stands out, words on a layer make the second line");
        Check(ReferenceEquals(rows, search.Rows()), "layer search: the same list until something changes");

        // The first step goes to the first result itself, the next ones on and round
        search.Text = "title";
        search.Step(1);
        bool one = session.Selection == second;
        search.Step(1);
        bool two = session.Selection == first;
        search.Step(1);
        bool round = session.Selection == second;
        search.Step(-1);
        Check(one && two && round && session.Selection == first, "layer search: next and previous go round the results");

        // An edit keeps the result one stands on
        session.EditProperty(second, "name", "Caption");
        Check(Look() == $"[Home 1] *{first}" && search.Total == 1, $"layer search: follows an edit ({Look()})");
        session.Undo();
        Check(Look() == $"[Home 2] {second} *{first}", $"layer search: and an undo ({Look()})");

        search.Text = "закрыть";
        bool here = search.Total == 0 && search.Current is null;
        search.AllScreens = true;
        Check(here && Look() == "[Volume 1] *close-volume", $"layer search: every screen when asked, any case ({Look()})");
        search.Step(1);
        Check(session.ActiveScreen == "volume" && session.Selection == "close-volume" && search.Total == 1, "layer search: a result on another screen shows that screen");
        search.AllScreens = false;
        search.Text = "Audio";
        search.Step(1);
        Check(session.ActiveScreen == "audio" && session.Selection is null, "layer search: a found screen is shown, no layer stays selected");

        session.ShowScreen("home");
        search.Text = "volume";
        search.Kind = "label";
        Check(Look() == $"[Home 2] *{second} {first}" && search.Kinds.SequenceEqual([("label", 2)]) && search.Narrowed, "layer search: one kind leaves the screens out");
        search.Kind = "button";
        Check(search.Total == 0 && search.Kinds.SequenceEqual([("label", 2)]), "layer search: the kinds keep their numbers whatever is chosen");
        search.Kind = null;
        search.MatchCase = true;
        Check(Look() == $"[Home 1] *{second}", $"layer search: match case ({Look()})");
        search.MatchCase = false;
        search.Text = "title";
        search.WholeWords = true;
        Check(Look() == $"[Home 1] *{first}" && search.Narrowed, $"layer search: whole words ({Look()})");
        search.WholeWords = false;

        search.Fold("home");
        Check(Look() == "[Home 2]" && search.Total == 2 && search.Current is null, "layer search: a folded group keeps its number");
        search.Fold("home");
        Check(Look() == $"[Home 2] *{second} {first}" && !search.Narrowed, "layer search: and opens again");

        string before = session.Document.Serialize();
        search.Step(1);
        search.Step(1);
        Check(session.Document.Serialize() == before, "layer search: looking changes nothing in the document");
        Check(new LayerSearch(EditorSession.Empty()) { Text = "a" } is { Total: 0, Current: null }, "layer search: nothing in a blank project");
    }
}
