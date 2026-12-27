using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Agent;
using Editor.Core.Panels;

// The line at the bottom of the window without a window (stage 05).
internal static partial class Program
{
    static void CheckStatus(string dir)
    {
        string file = Path.Combine(dir, "Status.studio.json");
        File.WriteAllText(file, AudioWithWayBack().Serialize());
        using var project = ProjectFile.Open(file);
        var session = new EditorSession(project.Saved);
        var line = new StatusModel(session);

        var clean = line.Read();
        Check(clean.Errors == 0 && clean.Warnings == 0 && clean.Selected == 0 &&
            clean.ScreenName == session.Screen(session.ActiveScreen).Name, "status: a clean sample has no problems");

        var screen = session.Screens[0];
        var layer = screen.Layers[0];
        session.SetRect(layer.Key, layer.Rect with { X = -10 });
        var outside = line.Read();
        Check(outside.Errors == 0 && outside.Warnings == 1 && outside.Problems[0] is
            { Kind: ProblemKind.OutsidePanel, Field: "rect", Link: null } found &&
            found.Layer == layer.Key && found.LayerName == layer.Name && found.Screen == screen.Key && found.ScreenName == screen.Name,
            "status: a layer past the edge is one warning with its screen and name");
        Check(outside.Warnings == StudioCommands.Check(session.Document).Count(i => (string)i!["severity"]! == "warning"),
            "status: the window counts what the agent is told");

        session.ShowScreen(session.Screens[1].Key);
        Check(ReferenceEquals(line.Read().Problems, outside.Problems), "status: looking around does not check the document again");
        line.Show(outside.Problems[0]);
        Check(session.ActiveScreen == screen.Key && session.Selection == layer.Key && line.Read().Selected == 1,
            "status: a click on the problem selects its layer on its screen");
        session.SelectAll();
        Check(line.Read().Selected == screen.Layers.Count, "status: the number of selected layers");

        session.Undo();
        Check(line.Read().Warnings == 0, "status: undo takes the warning away");

        var data = JsonNode.Parse(session.Document.Serialize())!.AsObject();
        var link = data["document"]!["links"]!.AsArray();
        var broken = link[0]!;
        string source = (string)broken["source"]!;
        broken["target"] = "page-404";
        var other = new EditorSession(StudioDocument.Read(data.ToJsonString()));
        var otherLine = new StatusModel(other);
        var error = otherLine.Read();
        Check(error.Errors == 1 && error.Problems[0] is { Error: true, Kind: ProblemKind.BrokenLink, Field: "target" } bad &&
            bad.Link == (string)broken["key"]! && bad.Layer == source, "status: a link with no target is an error on its button");
        // Past each edge on two screens, with the broken link: the same list the agent gets, in the same order
        var edge = other.Size;
        var last = other.Screens[^1].Layers[0];
        other.SetRect(last.Key, last.Rect with { X = edge.Width - last.Width + 1 });
        other.SetRect(layer.Key, layer.Rect with { Y = edge.Height - layer.Height + 1 });
        var flush = other.Screens[1].Layers[0];
        other.SetRect(flush.Key, flush.Rect with { X = edge.Width - flush.Width, Y = 0 });
        // After them the screens the broken link cut off
        var told = StudioCommands.Check(other.Document).Select(i => (string?)i!["link"] ?? (string?)i["layer"] ?? (string?)i["screen"]).ToList();
        Check(told.Count(key => other.Screens.All(screen => screen.Key != key)) == 3 &&
            otherLine.Read().Problems.Select(problem => problem.Link ?? problem.Layer ?? problem.Screen).SequenceEqual(told),
            "status: the window and the agent list the same problems, a layer at the very edge is none");
        otherLine.Show(error.Problems[0]);
        Check(other.Selection == source, "status: a click on the broken link selects its button");

        session.Select(null);
        session.StartTry();
        line.Show(outside.Problems[0]);
        Check(session.Selection is null, "status: Try ignores the list");
        session.StopTry();
    }
}
