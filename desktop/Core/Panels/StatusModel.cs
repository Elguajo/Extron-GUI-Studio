using System.Text.Json.Nodes;
using Extron.Studio.Core.Agent;

namespace Extron.Studio.Core.Panels;

public enum ProblemKind { BrokenLink, OutsidePanel }

// One line of the problem list. Screen and Layer say what a click selects; both are null when nothing on a screen
// stands for the problem (a link whose button is gone). The window has the words in its language.
public sealed record Problem(bool Error, ProblemKind Kind, string Field, string? Screen = null, string? ScreenName = null,
    string? Layer = null, string? LayerName = null, string? Link = null);

public sealed record StatusState(string ScreenName, int Selected, IReadOnlyList<Problem> Problems)
{
    public int Errors => Problems.Count(problem => problem.Error);
    public int Warnings => Problems.Count - Errors;
}

// The line at the bottom of the window. The problems are the agent's own check (StudioCommands.Check), so the window
// and the agent never disagree; its note on a Studio/1 document is no problem and is left out.
public sealed class StatusModel(EditorSession session)
{
    private StudioDocument? checkedDocument;
    private IReadOnlyList<Problem> problems = [];

    public StatusState Read() => new(session.Screen(session.ActiveScreen).Name, session.Selected.Count, Problems());

    // A line of the list was clicked: its layer becomes the selection, on whatever screen it stands.
    public void Show(Problem problem)
    {
        if (session.Trying) return;
        if (problem.Layer is { } layer && session.Layer(layer) is not null) session.Select(layer);
    }

    // The check copies the document, so it runs once for each document, not on every selection or mouse move.
    private IReadOnlyList<Problem> Problems()
    {
        if (ReferenceEquals(checkedDocument, session.Document)) return problems;
        checkedDocument = session.Document;
        return problems = [.. StudioCommands.Check(session.Document).Select(issue => Line(issue!.AsObject())).OfType<Problem>()
            .OrderByDescending(problem => problem.Error)];
    }

    private Problem? Line(JsonObject issue)
    {
        string severity = issue["severity"]!.GetValue<string>();
        if (severity == "info") return null;
        string field = issue["field"]!.GetValue<string>();
        string? link = issue["link"]?.GetValue<string>();
        var kind = link is null ? ProblemKind.OutsidePanel : ProblemKind.BrokenLink;
        string? key = link is null ? issue["layer"]!.GetValue<string>()
            : session.Document.Behavior!.Links.FirstOrDefault(item => item.Key == link)?.Source;
        var owner = key is null ? null : session.OwnerOf(key);
        return new(severity == "error", kind, field, owner?.Key, owner?.Name,
            owner is null ? null : key, owner is null ? null : session.Layer(key)!.Name, link);
    }
}
