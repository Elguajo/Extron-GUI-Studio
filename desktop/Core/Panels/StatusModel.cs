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

// The line at the bottom of the window. The problems follow the agent's check (StudioCommands.Check): the same broken links
// and the same rule for the panel's edge, so the window and the agent agree (StatusTests compares them).
// The agent also checks an Offline Page that is switched off; the window has no such screen to lead to.
public sealed class StatusModel(EditorSession session)
{
    private StudioDocument? checkedDocument;
    private IReadOnlyList<Problem> problems = [];

    public StatusState Read() => new(session.Blank ? "" : session.Screen(session.ActiveScreen).Name, session.Selected.Count, Problems());

    // A line of the list was clicked: its layer becomes the selection, on whatever screen it stands.
    public void Show(Problem problem)
    {
        if (session.Trying) return;
        if (problem.Layer is { } layer && session.Layer(layer) is not null) session.Select(layer);
    }

    // Asked of the session's own layers once for each document: the agent's check copies the document and reads its JSON,
    // which took an arrow key at 500 layers from 11-14 ms to 20 and more (Bench).
    private IReadOnlyList<Problem> Problems()
    {
        if (ReferenceEquals(checkedDocument, session.Document)) return problems;
        checkedDocument = session.Document;
        var found = new List<Problem>();
        foreach (var issue in session.Document.Behavior?.Issues ?? [])
        {
            string? source = session.Document.Behavior!.Links.FirstOrDefault(link => link.Key == issue.LinkKey)?.Source;
            var owner = source is null ? null : session.OwnerOf(source);
            found.Add(new(true, ProblemKind.BrokenLink, issue.Field, owner?.Key, owner?.Name,
                owner is null ? null : source, owner is null ? null : session.Layer(source)!.Name, issue.LinkKey));
        }
        foreach (var screen in session.Screens)
            foreach (var layer in screen.Layers)
                if (StudioCommands.Outside(layer.Rect, session.Size))
                    found.Add(new(false, ProblemKind.OutsidePanel, "rect", screen.Key, screen.Name, layer.Key, layer.Name));
        return problems = found;
    }
}
