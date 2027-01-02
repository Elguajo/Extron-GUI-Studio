using Editor.Core.Editing;
using Editor.Core.Model;

namespace Editor.Core.Panels;

public enum InspectorSubject { Layer, Layers, Screen }

// What the card says under its behaviour lines; the window has the words in its language
public enum BehaviorHint { None, NoActions, OpensLogic, SelectsSource, StartOpensFirst, NothingOpens }

// A behaviour line: the button's own link (LinkKey), or a link into this screen with the layer it starts at (Source).
// SourceName says whose it is where the lines are of several buttons
public sealed record BehaviorEntry(BehaviorStep Step, string? LinkKey = null, string? Source = null, string? SourceName = null);

// What the right card shows. Layer is null for several layers and for a screen; Bounds frames what is selected.
public sealed record InspectorState(InspectorSubject Subject, ScreenView Screen, LayerView? Layer, int Count, PixelRect? Bounds, bool Start,
    bool HasBehavior, IReadOnlyList<BehaviorEntry> Behavior, BehaviorHint Hint, bool CanRename, string? Group = null);

// A field being typed into: whose it is and what it said before
public sealed record FieldEdit(string Key, string Field, bool Screen, string Original);

// The right card: the selected layer, the selected layers or, with nothing selected, the screen, as Figma's right
// panel shows the page. Properties in Design, the record in Logic, only its head in Try.
public sealed class InspectorModel(EditorSession session)
{
    // The fields of several layers: the gap between them on each axis
    public const string GapX = "gapX", GapY = "gapY";
    // The name of the group that is selected (05-145)
    public const string GroupName = DocumentRules.GroupName;

    public bool Shown => !session.Trying && !session.Blank;
    public bool ShowsProperties => session.Mode == EditorMode.Design;
    public bool ShowsCode => session.Mode == EditorMode.Logic && session.Selected.Count <= 1;

    public InspectorState Read()
    {
        var screen = session.Screen(session.ActiveScreen);
        // Several buttons in Logic: what each of them does (05-084)
        if (session.LinkSources is { Count: > 0 } buttons && session.Selected.Count > 1)
        {
            List<BehaviorEntry> all = [.. buttons.SelectMany(button => session.LinksFrom(button).Select(link => new BehaviorEntry(session.StepOf(link), LinkKey: link.Key, SourceName: session.Layer(button)!.Name)))];
            return new(InspectorSubject.Layers, screen, null, session.Selected.Count, session.SelectionBounds, false, true, all,
                all.Count == 0 ? BehaviorHint.NoActions : BehaviorHint.None, false);
        }
        if (session.Selected.Count > 1)
            return new(InspectorSubject.Layers, screen, null, session.Selected.Count, session.SelectionBounds, false, false, [], BehaviorHint.None,
                session.CanEdit && session.SelectedGroup is not null, session.SelectedGroup is { } group ? session.GroupName(group) : null);
        if (session.Layer(session.Selection) is { } layer)
        {
            bool button = ControlCatalog.RunsLinks(layer.Kind);
            List<BehaviorEntry> own = button ? [.. session.LinksFrom(layer.Key).Select(link => new BehaviorEntry(session.StepOf(link), LinkKey: link.Key))] : [];
            return new(InspectorSubject.Layer, screen, layer, 1, layer.Rect, false, button, own,
                own.Count == 0 ? BehaviorHint.NoActions : session.Mode == EditorMode.Design ? BehaviorHint.OpensLogic : BehaviorHint.None, session.CanEdit);
        }
        bool start = session.IsStart(screen.Key);
        // The links that lead here: a line selects the button it starts at
        var here = session.LinksTo(screen.Key).Select(link =>
            new BehaviorEntry(session.StepOf(link), Source: link.Source, SourceName: session.Layer(link.Source)?.Name ?? link.Source)).ToList();
        return new(InspectorSubject.Screen, screen, null, 0, null, start, true, here,
            here.Count > 0 ? BehaviorHint.SelectsSource : start ? BehaviorHint.StartOpensFirst : BehaviorHint.NothingOpens,
            session.CanEdit && screen.Kind != ScreenKind.Special);
    }

    // ---------- A field ----------

    // Null where nothing may be edited
    public FieldEdit? Begin(string field, string text) => session.CanEdit
        ? new(Owner, field, session.Selection is null, text) : null;

    // Several layers own a field together, so another set of layers is another owner
    private string Owner => session.Selected.Count > 1 ? string.Join('\n', session.Selected) : session.Selection ?? session.ActiveScreen;

    // False once another layer or screen took the card: the edit is then dropped.
    public bool Holds(FieldEdit edit) => edit.Key == Owner;

    // Unchanged text leaves the document alone; a value the document refuses throws with the reason.
    public void Apply(FieldEdit edit, string text)
    {
        if (!session.CanEdit || edit.Original == text) return;
        if (edit.Field is GapX or GapY) session.SpaceSelection(edit.Field == GapX ? LayerAxis.Horizontal : LayerAxis.Vertical, PixelText.Read(text));
        else if (edit.Field == GroupName) session.NameGroup(text);
        else if (session.Selected.Count > 1) session.EditSelection(edit.Field, text);
        else session.EditProperty(edit.Key, edit.Field, text, edit.Screen);
    }

    // ---------- A button's own link, in Logic ----------

    // The other things the link may do: a popup is shown or hidden, a page is only gone to.
    public IReadOnlyList<LinkAction> ActionsFor(string linkKey) =>
        session.Document.Behavior?.Links.FirstOrDefault(link => link.Key == linkKey) is { Action: not LinkAction.Navigate }
            ? [LinkAction.ShowPopup, LinkAction.HidePopup] : [];
}
