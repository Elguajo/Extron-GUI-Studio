using Editor.Core.Editing;
using Editor.Core.Model;

namespace Editor.Core.Panels;

public enum ProblemKind { BrokenLink, OutsideCanvas, NoWayIn, NoWayOut, NumberTaken, NumberWrong }

// One line of the problem list. Screen and Layer say what a click selects; Layer is null when the screen itself is
// meant (05-084), both are null when nothing on a screen stands for the problem (a link whose button is gone).
// Number: which one is wrong, "Control ID 8101". The window has the words in its language.
public sealed record Problem(bool Error, ProblemKind Kind, string Field, string? Screen = null, string? ScreenName = null,
    string? Layer = null, string? LayerName = null, string? Link = null, string? Number = null);

// The buttons of a screen that have no link (05-084). No problem: most of them run the equipment, which the program does.
// Listed under the problems and not counted.
public sealed record IdleButtons(string Screen, string ScreenName, IReadOnlyList<string> Buttons);

public sealed record StatusState(string ScreenName, int Selected, IReadOnlyList<Problem> Problems)
{
    public int Errors => Problems.Count(problem => problem.Error);
    public int Warnings => Problems.Count - Errors;
}

// The line at the bottom of the window. The problems follow the agent's check (EditorCommands.Check): the same broken links,
// the same rule for the canvas's edge and the same way through the screens and the same wrong numbers, so the window and the agent agree (StatusTests compares them).
// The agent also checks a special screen that is switched off; the window has no such screen to lead to.
public sealed class StatusModel(EditorSession session)
{
    private Document? checkedDocument;
    private IReadOnlyList<Problem> problems = [];
    private Document? numbersOf;
    private IReadOnlyList<WrongNumber> wrongNumbers = [];

    public StatusState Read() => new(session.Blank ? "" : session.Screen(session.ActiveScreen).Name, session.Selected.Count, Problems());

    // A line of the list was clicked: its layer becomes the selection, on whatever screen it stands.
    public void Show(Problem problem)
    {
        if (session.Trying) return;
        if (problem.Layer is { } layer) { if (session.Layer(layer) is not null) session.Select(layer); }
        else if (problem.Screen is { } screen && session.Screens.Any(one => one.Key == screen)) session.ShowScreen(screen);
    }

    // A project without links is run by its program, so there is nothing to tell
    public IReadOnlyList<IdleButtons> Idle()
    {
        if (session.Document.Behavior is not { Links.Count: > 0 } graph) return [];
        var linked = graph.Links.Select(link => link.Source).ToHashSet(StringComparer.Ordinal);
        return [.. session.Screens.Select(screen => new IdleButtons(screen.Key, screen.Name,
            [.. screen.Layers.Where(layer => !layer.Hidden && ControlCatalog.RunsLinks(layer.Kind) && !linked.Contains(layer.Key)).Select(layer => layer.Key)])).Where(idle => idle.Buttons.Count > 0)];
    }

    public void Show(IdleButtons idle)
    {
        if (!session.Trying) session.SelectMany(idle.Buttons);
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
                if (LayerGeometry.Outside(layer.Rect, session.Size))
                    found.Add(new(false, ProblemKind.OutsideCanvas, "rect", screen.Key, screen.Name, layer.Key, layer.Name));
        if (session.Document.Behavior is { } graph)
            foreach (var (key, problem) in new ScreenFlow([.. session.Screens.Select(screen => new FlowScreen(screen.Key, screen.Kind,
                [.. screen.Layers.Where(layer => ControlCatalog.RunsLinks(layer.Kind)).Select(layer => layer.Key)]))], graph.Links, graph.StartPage).Problems)
                found.Add(new(false, problem == FlowProblem.NoWayIn ? ProblemKind.NoWayIn : ProblemKind.NoWayOut, "links", key, session.Screen(key).Name));
        // They are read from all the elements of the project, and an arrow key changes none
        if (!ReferenceEquals(numbersOf, session.BeforeMoves)) (numbersOf, wrongNumbers) = (session.BeforeMoves, session.Document.WrongNumbers());
        foreach (var wrong in wrongNumbers)
            if (session.Screens.FirstOrDefault(one => one.Key == wrong.Screen) is { } owner)
                found.Add(new(false, wrong.Taken ? ProblemKind.NumberTaken : ProblemKind.NumberWrong, wrong.Path, owner.Key, owner.Name,
                    wrong.Layer, wrong.Layer is { } layer ? session.Layer(layer)!.Name : null, Number: $"{wrong.Label} {wrong.Value}"));
        return problems = found;
    }
}
