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
        CheckLayerList(project);
    }

    static EditorSession Reopened(ProjectFile project, EditorSession session)
    {
        project.Save(session.Document);
        using var copy = ProjectFile.Open(project.Path);
        return new EditorSession(copy.Saved);
    }

    static void CheckLayerList(ProjectFile project)
    {
        var session = new EditorSession(project.Saved);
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
