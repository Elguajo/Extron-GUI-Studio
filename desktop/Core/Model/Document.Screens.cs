using System.Text.Json.Nodes;

namespace Editor.Core.Model;

public sealed record ScreenDeleted(Document Document, int Links);

// A page or popup deleted, copied and put elsewhere in the list (05-134). The special screen is only switched on and off.
public sealed partial class Document
{
    // The screen goes with its layers and every link of theirs, and with the links that lead to it: a link that lost its
    // end stops Try (the owner's decision of 01.01.2027). Links: how many went.
    public ScreenDeleted DeleteScreen(string key)
    {
        var draft = DraftFor(nameof(DeleteScreen));
        var (collection, index) = PlaceInList(key);
        if (collection == "pages" && PageCount == 1) throw new InvalidOperationException("The last page cannot be deleted.");
        var gone = draft.Screen(key).Layers.Select(LayerClip.KeyOf).Append(key).ToHashSet(StringComparer.Ordinal);
        draft.RemoveScreen(collection, index);
        var root = draft.EditFrame();
        if (root["startPage"]!.GetValue<string>() == key) root["startPage"] = draft.Screens[0].Key;
        var links = root["links"]!.AsArray();
        var lost = links.Where(link => gone.Contains(link!["source"]!.GetValue<string>()) || gone.Contains(link["target"]!.GetValue<string>())).ToList();
        foreach (var link in lost) links.Remove(link);
        return new(new Document(draft), lost.Count);
    }

    // The copy stands right after the original with numbers of its own. Its buttons do what the original's do, and one that
    // closes the original popup closes the copy (GiveLinks). The links that lead to the original stay with it.
    public ScreenAdded DuplicateScreen(string key)
    {
        var draft = DraftFor(nameof(DuplicateScreen));
        var (collection, index) = PlaceInList(key);
        var original = draft.Screen(key);
        var keys = KeysOf(draft.Screens);
        ReserveLinkEnds(keys);
        var numbers = NumbersOf(draft.Screens);
        string Free(string of) => Enumerable.Range(2, int.MaxValue - 2).Select(n => $"{of}-{n}").First(keys.Add);

        var page = original.Page.DeepClone().AsObject();
        string copyKey = Free(key), name = $"{page["name"]?.GetValue<string>()} copy";
        page["key"] = copyKey;
        page["name"] = Enumerable.Range(1, int.MaxValue - 1).Select(n => n == 1 ? name : $"{name} {n}")
            .First(one => !draft.Screens.Any(screen => string.Equals(screen.Page["name"]?.GetValue<string>(), one, StringComparison.OrdinalIgnoreCase)));
        numbers.Give(page);
        // In the row nobody touched the others make room; on a map laid out by hand the copy stands beside the original
        if (draft.Screens.Any(screen => PlaceOf(screen.Page) is not null))
        {
            var now = ScreenPlaces();
            page[DocumentRules.Place] = Written(ScreenMap.Free([.. now.Values], new(now[key].X + Size.Width + ScreenMap.Gap, now[key].Y), Size));
        }

        var made = new List<JsonObject>();
        var copies = new List<(string, string, string)>();
        foreach (var layer in original.Layers)
        {
            var copy = layer.DeepClone().AsObject();  // a lock stays: the copy of a screen is whole in its place
            string from = LayerClip.KeyOf(layer), to = Free(from);
            copy["key"] = to;
            numbers.Give(copy);
            made.Add(copy);
            copies.Add((from, to, copyKey));
        }
        Regroup(made, GroupKeys(draft.Screens));
        var links = frame["links"]!.AsArray().Select(link => link!.AsObject()).ToList();
        draft.InsertScreen(new() { ["page"] = page, ["layers"] = new JsonArray() }, collection, index + 1);
        var there = draft.Screen(copyKey);
        for (int i = 0; i < made.Count; i++) there.Insert(i, made[i]);
        GiveLinks(draft, links, key, copies);
        return new(new Document(draft), copyKey);
    }

    // index: the place among the pages, or among the popups, 0 the first. An exported file lists its pages in this order.
    public Document ReorderScreen(string key, int index)
    {
        var draft = DraftFor(nameof(ReorderScreen));
        var (collection, from) = PlaceInList(key);
        if (index < 0 || index >= frame[collection]!.AsArray().Count) throw new InvalidOperationException($"There is no place {index} among the {collection}.");
        if (index == from) return this;
        draft.MoveScreen(collection, from, index);
        return new Document(draft);
    }

    private (string Collection, int Index) PlaceInList(string key)
    {
        foreach (string collection in new[] { "pages", "popups" })
        {
            var screens = frame[collection]!.AsArray();
            for (int i = 0; i < screens.Count; i++)
                if (screens[i]!["page"]!["key"]!.GetValue<string>() == key) return (collection, i);
        }
        throw new InvalidOperationException($"'{key}' is not a page or popup.");
    }
}
