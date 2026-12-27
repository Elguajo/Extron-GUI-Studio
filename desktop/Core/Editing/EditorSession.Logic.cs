using Editor.Core.Model;

namespace Editor.Core.Editing;

// The links of a button to give to others (05-084): they know their screens only in the project they were taken in
public sealed record LinkSet(string Origin, IReadOnlyList<(ControlEvent Event, StudioAction Action, string Target)> Links);

// Logic: links and the way they show. Layers are left as they are here.
public sealed partial class EditorSession
{
    private string? selectedLink, chosenScreen;

    public bool CanLink => Mode == EditorMode.Logic && !Trying && !Blank;

    // The selected buttons: a link made now starts at each of them
    public IReadOnlyList<string> LinkSources =>
        CanLink ? [.. SelectedLayers.Where(layer => ControlCatalog.RunsLinks(layer.Kind)).Select(layer => layer.Key)] : [];

    // An arrow taken by a click (05-084). Its button is selected with it, so the cards show where it starts.
    public string? SelectedLink => CanLink && selectedLink is { } key && Selected is [var source] && LinkOf(key)?.Source == source ? key : null;

    public void SelectLink(string key)
    {
        if (!CanLink || LinkOf(key) is not { } link || OwnerOf(link.Source) is not { } owner) return;
        ActiveScreen = owner.Key;
        Selected = [link.Source];
        selectedLink = key;
        Notify();
    }

    private VisualLink? LinkOf(string key) => Document.Behavior?.Links.FirstOrDefault(link => link.Key == key);

    // The links that stand out while the others pale (05-084): the selected arrow, those of the selected buttons, or
    // those into and out of the screen that was clicked. Null: nothing is chosen, or it has none, and all look alike.
    public IReadOnlySet<string>? LitLinks
    {
        get
        {
            if (!CanLink || Document.Behavior is not { } graph) return null;
            if (SelectedLink is { } one) return new HashSet<string>(StringComparer.Ordinal) { one };
            var from = Selected.Count > 0 ? selectedSet
                : Screens.FirstOrDefault(screen => screen.Key == chosenScreen)?.Layers.Select(layer => layer.Key).ToHashSet(StringComparer.Ordinal);
            if (from is null) return null;
            var lit = graph.Links.Where(link => from.Contains(link.Source) || Selected.Count == 0 && link.Target == chosenScreen)
                .Select(link => link.Key).ToHashSet(StringComparer.Ordinal);
            return lit.Count == 0 ? null : lit;
        }
    }

    public void CreateLink(string source, string target) => CreateLinks([source], target);

    // One undo step for all the buttons. One that has the link already keeps it.
    public void CreateLinks(IReadOnlyCollection<string> sources, string target)
    {
        RequireSources(sources);
        if (Screen(target).Kind == ScreenKind.Offline) throw NoLink();
        Give(sources, Document, [(ControlEvent.Press, Screen(target).Kind == ScreenKind.Popup ? StudioAction.ShowPopup : StudioAction.Navigate, target)]);
    }

    // An arrow let go in the empty: a screen is made for it, both in one undo step. The buttons stay selected. Its key.
    public string CreateLinksToNew(IReadOnlyCollection<string> sources, bool popup)
    {
        RequireSources(sources);
        var added = WithNewScreen(popup);
        Give(sources, added.Document, [(ControlEvent.Press, popup ? StudioAction.ShowPopup : StudioAction.Navigate, added.Key)]);
        return added.Key;
    }

    // What the selected button does, to give to others: the selected arrow alone, or all of them
    public LinkSet? SelectionLinks
    {
        get
        {
            if (!CanLink || Selected.Count != 1) return null;
            var links = LinksFrom(Selected[0]).Where(link => SelectedLink is not { } one || link.Key == one).ToList();
            return links.Count == 0 ? null : new(origin, [.. links.Select(link => (link.Event, link.Action, link.Target))]);
        }
    }

    public bool CanTakeLinks(LinkSet? set) => set is not null && set.Origin == origin && LinkSources.Count > 0 && set.Links.Any(Leads);

    // Added to what the buttons do already
    public void GiveLinks(LinkSet set)
    {
        if (CanTakeLinks(set)) Give(LinkSources, Document, [.. set.Links.Where(Leads)]);
    }

    // The screen is still there, and still of the kind the action needs
    private bool Leads((ControlEvent Event, StudioAction Action, string Target) link) => Screens.Any(screen =>
        screen.Key == link.Target && screen.Kind == (link.Action == StudioAction.Navigate ? ScreenKind.Page : ScreenKind.Popup));

    public void EditLink(string key, ControlEvent? trigger, StudioAction? action = null)
    {
        if (!CanLink || LinkOf(key) is not { } link) return;
        Commit(history.Apply(d => trigger is { } when ? d.EditLink(key, when, action ?? link.Action) : d.RemoveLink(key)));
    }

    public void DeleteSelectedLink()
    {
        if (SelectedLink is { } key) EditLink(key, null);
    }

    public void RetargetLink(string key, string target)
    {
        if (!CanLink || LinkOf(key) is null) return;
        Commit(history.Apply(d => d.RetargetLink(key, target)));
    }

    // ---------- The map ----------

    public void PlaceScreen(string key, ScreenPlace place) => Lay(d => d.PlaceScreen(key, place.X, place.Y));

    public void ArrangeScreens() => Lay(d => d.ArrangeScreens());

    private void Lay(Func<StudioDocument, StudioDocument> change)
    {
        if (!CanLink) throw new InvalidOperationException("Screens are moved in Logic.");
        var laid = change(Document);
        if (!ReferenceEquals(laid, Document)) Commit(history.Apply(_ => laid));
    }

    private void Give(IReadOnlyCollection<string> sources, StudioDocument document, IReadOnlyList<(ControlEvent Event, StudioAction Action, string Target)> links)
    {
        if (document.Behavior is null) document = document.WithLinks([]);
        var linked = document;
        foreach (string source in sources)
            foreach (var link in links) linked = linked.AddLink(source, link.Event, link.Action, link.Target).Document;
        if (!ReferenceEquals(linked, document)) Commit(history.Apply(_ => linked));
    }

    private void RequireSources(IReadOnlyCollection<string> sources)
    {
        if (!CanLink || sources.Count == 0 || sources.Any(source => !ControlCatalog.RunsLinks(Layer(source)?.Kind))) throw NoLink();
    }

    private static InvalidOperationException NoLink() => new("Choose a button and a page or popup in Logic.");
}
