namespace Editor.Core.Model;

// Layers of one screen that stand evenly (05-106). A group (05-076) whose layers are all here is one object, as in Figma.
public sealed class SmartSelection
{
    private readonly Dictionary<string, int> unitOf = new(StringComparer.Ordinal);
    private readonly IReadOnlyList<IReadOnlyDictionary<string, PixelRect>> units;
    private readonly IReadOnlyList<PixelRect> frames;
    public SmartLayout Layout { get; }

    private SmartSelection(IReadOnlyList<IReadOnlyDictionary<string, PixelRect>> units, IReadOnlyList<PixelRect> frames, SmartLayout layout)
    {
        (this.units, this.frames, Layout) = (units, frames, layout);
        for (int i = 0; i < units.Count; i++)
            foreach (string key in units[i].Keys) unitOf[key] = i;
    }

    // group: what a layer moves together with, null when alone
    internal static SmartSelection? Of(IEnumerable<(string Key, PixelRect Rect, string? Group)> layers)
    {
        List<IReadOnlyDictionary<string, PixelRect>> units = [.. layers.GroupBy(layer => layer.Group is { } group ? (group, "") : ("", layer.Key))
            .Select(unit => unit.ToDictionary(layer => layer.Key, layer => layer.Rect, StringComparer.Ordinal))];
        List<PixelRect> frames = [.. units.Select(unit => LayerGeometry.Bounds(unit.Values)!.Value)];
        return SmartLayout.Of(frames) is { } layout ? new(units, frames, layout) : null;
    }

    public int Count => units.Count;
    public PixelRect FrameAt(int slot) => frames[Layout.Order[slot]];
    public IReadOnlyCollection<string> KeysAt(int slot) => [.. units[Layout.Order[slot]].Keys];

    // The units of these layers; a key that is not here is refused
    internal IReadOnlyList<int> Units(IEnumerable<string> keys) => [.. keys.Select(key => unitOf.TryGetValue(key, out int unit) ? unit
        : throw new InvalidOperationException($"Layer '{key}' is not one of the layers given.")).Distinct()];

    // Where the layers of a unit stand once its frame is there. Of another size, a group is stretched with it.
    internal IEnumerable<KeyValuePair<string, PixelRect>> Put(int unit, PixelRect frame)
    {
        if (frame != default && (frame.Width, frame.Height) != (frames[unit].Width, frames[unit].Height))
            return units[unit].Keys.Zip(LayerGeometry.Scale([.. units[unit].Values], frame), KeyValuePair.Create);
        double dx = frame.X - frames[unit].X, dy = frame.Y - frames[unit].Y;
        return units[unit].Select(layer => KeyValuePair.Create(layer.Key, layer.Value with { X = layer.Value.X + dx, Y = layer.Value.Y + dy }));
    }

    internal Dictionary<string, PixelRect> Places(IReadOnlyList<int> order, (LayerAxis, double)? gap = null) =>
        order.Zip(Layout.Lay(order, gap)).SelectMany(pair => Put(pair.First, pair.Second)).ToDictionary(StringComparer.Ordinal);

    // The object a layer belongs to
    public PixelRect FrameOf(string key) => frames[Units([key])[0]];

    // Every layer with another gap on one axis, for the canvas and the document alike. The first object stays, or the one
    // with the key object (05-136).
    public IReadOnlyDictionary<string, PixelRect> Spaced(LayerAxis axis, double gap, string? keyObject = null)
    {
        var places = Places(Layout.Order, (axis, gap));
        if (keyObject is null) return places;
        var from = units[Units([keyObject])[0]][keyObject];
        var to = places[keyObject];
        return places.ToDictionary(pair => pair.Key, pair => pair.Value with { X = pair.Value.X + from.X - to.X, Y = pair.Value.Y + from.Y - to.Y }, StringComparer.Ordinal);
    }

    // How much of the way of a held side its own object takes, when others between it and the end that stays grow too:
    // one half with one more of its size. So the side keeps to the mouse. far: the right or the bottom side.
    public double Share(IEnumerable<string> which, string held, LayerAxis axis, bool far)
    {
        if (Layout.Axis is { } way ? way != axis : !far) return 1;
        int Line(int slot) => axis == LayerAxis.Horizontal ? slot % Layout.Columns : slot / Layout.Columns;
        double Length(int slot) => axis == LayerAxis.Horizontal ? FrameAt(slot).Width : FrameAt(slot).Height;
        var units = Units(which);
        int own = Layout.Order.Index().First(slot => slot.Item == unitOf[held]).Index;
        double others = Enumerable.Range(0, Count).Where(slot => units.Contains(Layout.Order[slot]) && (far ? Line(slot) < Line(own) : Line(slot) > Line(own)))
            .GroupBy(Line).Sum(line => line.Max(Length));
        return Length(own) / (Length(own) + others);
    }

    // Every layer once the object of held has the rect to and the others of which grew or shrank as many times, on the
    // same side. For the canvas and the document alike.
    public IReadOnlyDictionary<string, PixelRect> Resized(IEnumerable<string> which, string held, PixelRect to)
    {
        int first = Units([held])[0];
        var from = frames[first];
        var sized = frames.ToArray();
        foreach (int unit in Units(which))
        {
            var (x, width) = Side(from.X, from.Width, to.X, to.Width, frames[unit].X, frames[unit].Width);
            var (y, height) = Side(from.Y, from.Height, to.Y, to.Height, frames[unit].Y, frames[unit].Height);
            sized[unit] = new(x, y, width, height);
        }
        sized[first] = to;
        return Layout.Order.Zip(Layout.Resized(sized, first)).SelectMany(pair => Put(pair.First, pair.Second)).ToDictionary(StringComparer.Ordinal);

        static (double At, double Length) Side(double from, double length, double to, double newLength, double at, double own)
        {
            if (newLength == length) return (at, own);
            double size = Math.Max(1, Pixels.ToWhole(own * newLength / Math.Max(1, length)));
            return (to == from ? at : Pixels.Same(to + newLength, from + length) ? at + own - size : at + Pixels.ToWhole((own - size) / 2), size);
        }
    }
}

public sealed partial class Document
{
    // Null when they do not stand evenly
    public SmartSelection? SmartOf(IReadOnlyCollection<string> layerKeys)
    {
        var (owner, indexes) = FindGroup(new Draft(this).Screens, layerKeys);
        var layers = indexes.Select(index => owner.Layers[index]).ToList();
        if (layers.Count < 2 || layers.Any(layer => layer["rect"] is not System.Text.Json.Nodes.JsonArray { Count: 4 })) return null;
        var whole = layers.GroupBy(layer => DocumentRules.GroupOf(layer)).Where(group => group.Key is not null &&
            owner.Layers.Count(layer => DocumentRules.GroupOf(layer) == group.Key) == group.Count()).Select(group => group.Key).ToHashSet();
        return SmartSelection.Of(layers.Select(layer => (LayerClip.KeyOf(layer), LayerClip.RectOf(layer),
            DocumentRules.GroupOf(layer) is { } group && whole.Contains(group) ? group : null)));
    }

    private SmartSelection Even(IReadOnlyCollection<string> layerKeys) => SmartOf(layerKeys)
        ?? throw new InvalidOperationException("The layers do not stand in an even row, column or grid. Tidy them up first.");

    // One gap everywhere on the axis; the first layer or the key object stays
    public Document SpaceEvenly(IReadOnlyCollection<string> layerKeys, LayerAxis axis, double gap, string? keyObject = null)
    {
        var smart = Even(layerKeys);
        int most = axis == LayerAxis.Horizontal ? Size.Width : Size.Height;
        if (gap < 0 || gap > most) throw new InvalidOperationException($"The gap must be a number of pixels from 0 to {most}.");
        if (smart.Layout.GapAfter(0, axis) is null) throw new InvalidOperationException("The layers have no gaps that way.");
        return Settled(smart.Spaced(axis, gap, keyObject));
    }

    // Some of them put together before another one, or behind it; the rest make room and the gaps stay
    public Document MoveInLayout(IReadOnlyCollection<string> layerKeys, IReadOnlyCollection<string> moved, string target, bool after)
    {
        var smart = Even(layerKeys);
        var units = smart.Units(moved);
        if (units.Count == 0) throw new InvalidOperationException("No layers to move are given.");
        int slot = SlotOf(smart, target) + (after ? 1 : 0);
        return Ordered(smart, smart.Layout.Moved([.. units], slot));
    }

    public Document SwapInLayout(IReadOnlyCollection<string> layerKeys, string one, string other)
    {
        var smart = Even(layerKeys);
        return Ordered(smart, smart.Layout.Swapped(smart.Units([one])[0], smart.Units([other])[0]));
    }

    // One of them gets another rect, the others given change as many times; the rest make room and the gaps stay
    public Document ResizeInLayout(IReadOnlyCollection<string> layerKeys, IReadOnlyCollection<string> which, string held, PixelRect to)
    {
        var smart = Even(layerKeys);
        if (to.Width < 1 || to.Height < 1) throw new InvalidOperationException($"The size must be at least 1 × 1, not {to.Width} × {to.Height}.");
        return Settled(smart.Resized(which, held, to));
    }

    // Copies stand right after their originals, the others make room
    public LayerCopies DuplicateInLayout(IReadOnlyCollection<string> layerKeys, IReadOnlyCollection<string> which)
    {
        var smart = Even(layerKeys);
        var units = smart.Units(which);
        if (units.Count == 0) throw new InvalidOperationException("No layers to copy are given.");
        // A unit is copied whole
        List<string> keys = [.. which.Concat(units.SelectMany(unit => smart.Put(unit, default)).Select(pair => pair.Key)).Distinct(StringComparer.Ordinal)];
        var copies = DuplicateLayers(keys, 0, 0);
        var copyOf = keys.Zip(copies.Keys).ToDictionary(pair => pair.First, pair => pair.Second, StringComparer.Ordinal);
        int[] order = [.. smart.Layout.Order.SelectMany(unit => units.Contains(unit) ? new[] { unit, unit } : [unit])];
        var frames = smart.Layout.Lay(order);
        var places = new Dictionary<string, PixelRect>(StringComparer.Ordinal);
        for (int slot = 0; slot < order.Length; slot++)
        {
            bool copy = slot > 0 && order[slot - 1] == order[slot];
            foreach (var (key, rect) in smart.Put(order[slot], frames[slot])) places[copy ? copyOf[key] : key] = rect;
        }
        return copies with { Document = copies.Document.WithRects(places) };
    }

    // The others close up
    public Document DeleteFromLayout(IReadOnlyCollection<string> layerKeys, IReadOnlyCollection<string> which)
    {
        var smart = Even(layerKeys);
        var units = smart.Units(which);
        if (units.Count == 0) throw new InvalidOperationException("No layers to delete are given.");
        List<string> gone = [.. units.SelectMany(unit => smart.Put(unit, default)).Select(pair => pair.Key)];
        var left = DeleteLayers(gone);
        var places = smart.Places([.. smart.Layout.Order.Where(unit => !units.Contains(unit))]);
        return places.Count == 0 ? left : left.WithRects(places);
    }

    private static int SlotOf(SmartSelection smart, string key)
    {
        int unit = smart.Units([key])[0];
        return smart.Layout.Order.Index().First(slot => slot.Item == unit).Index;
    }

    // The same order brings the same document back
    private Document Ordered(SmartSelection smart, IReadOnlyList<int> order) =>
        order.SequenceEqual(smart.Layout.Order) ? this : Settled(smart.Places(order));

    private Document Settled(IReadOnlyDictionary<string, PixelRect> places)
    {
        var rects = GroupRects([.. places.Keys]);
        return Placed(rects, rects.Keys.Select(key => places[key]));
    }
}
