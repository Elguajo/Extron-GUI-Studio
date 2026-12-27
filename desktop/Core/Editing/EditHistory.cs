using Editor.Core.Model;
using System.IO.Compression;

namespace Editor.Core.Editing;

// Undo and redo like PopkaStudio's state.js: a step is the whole document before an edit. Versions share the parts an
// edit left alone (StudioDocument.Parts), so a step costs only what was changed in it, and undo goes back to it at once
// (05-019). Edits of very many layers would still fill the memory: past Room the farthest steps are packed, as every
// step was before (03-003), and read back with the usual checks. Selection and the open screen belong to the UI.
public sealed class EditHistory
{
    private const int Limit = 200;
    // How many layers the steps may keep besides those of the current document
    private const int Room = 10_000;
    private static readonly TimeSpan Series = TimeSpan.FromMilliseconds(1500);
    // The nearest step is the last one in both
    private readonly List<Step> undo = [], redo = [];
    private readonly TimeProvider clock;
    private readonly int room;
    private string? lastKey;
    private long lastAt;
    private StudioDocument? gestureStart;

    public EditHistory(StudioDocument document, TimeProvider? clock = null) : this(document, clock, Room) { }

    internal EditHistory(StudioDocument document, TimeProvider? clock, int room)
    {
        Current = document;
        this.clock = clock ?? TimeProvider.System;
        this.room = room;
    }

    public StudioDocument Current { get; private set; }
    public bool CanUndo => undo.Count > 0 || (gestureStart is not null && !gestureStart.SameAs(Current));
    public bool CanRedo => redo.Count > 0;

    // PopkaStudio's change(fn, { key }): edits with the same key within 1.5 s of each other are one step
    // (a slider being dragged, a number being typed). Inside a gesture no step is added until it ends.
    // A rejected edit throws and changes nothing; an edit that changes nothing adds no step.
    public StudioDocument Apply(Func<StudioDocument, StudioDocument> edit, string? key = null)
    {
        var next = edit(Current);
        if (next.SameAs(Current)) return Current;
        if (gestureStart is null)
        {
            long now = clock.GetTimestamp();
            if (key is null || key != lastKey || clock.GetElapsedTime(lastAt, now) >= Series) Push(Current, next);
            lastKey = key;
            lastAt = now;
        }
        Current = next;
        return next;
    }

    // PopkaStudio's beginGesture(): one step for a whole drag. Unlike PopkaStudio, the step is added when the
    // gesture ends and only if the document changed, so a drag back to the start leaves no empty step.
    public void BeginGesture()
    {
        if (gestureStart is not null) throw new InvalidOperationException("A gesture is already in progress.");
        gestureStart = Current;
        lastKey = null;
    }

    public void EndGesture()
    {
        var start = gestureStart ?? throw new InvalidOperationException("No gesture is in progress.");
        gestureStart = null;
        if (!start.SameAs(Current)) Push(start, Current);
    }

    public bool Undo() => Go(undo, redo);

    public bool Redo() => Go(redo, undo);

    private bool Go(List<Step> from, List<Step> to)
    {
        if (gestureStart is not null) EndGesture();
        if (from.Count == 0) return false;
        var left = Current;
        Current = from[^1].Read(left);
        from.RemoveAt(from.Count - 1);
        to.Add(new Step(left, left.Apart(Current)));
        Tidy();
        lastKey = null;
        return true;
    }

    // The project's name follows its file and is no edit: every step gets it, so no undo brings the old one back.
    public void Rename(string name)
    {
        if (gestureStart is not null) EndGesture();
        var renamed = StudioDocument.Renaming(name);
        Current = renamed(Current);
        foreach (var step in undo.Concat(redo)) step.Rename(name, renamed);
    }

    private void Push(StudioDocument document, StudioDocument next)
    {
        undo.Add(new Step(document, document.Apart(next)));
        if (undo.Count > Limit) undo.RemoveAt(0);
        redo.Clear();
        Tidy();
    }

    // The nearest step stays as it is whatever it costs: it is the one most likely to be asked for
    private void Tidy()
    {
        int kept = undo.Sum(step => step.Weight) + redo.Sum(step => step.Weight);
        while (kept > room)
        {
            // The steps are packed from the far end on, so in each list the live ones are the last ones
            int back = undo.FindIndex(step => step.Live), forth = redo.FindIndex(step => step.Live);
            int before = back < 0 ? 0 : undo.Count - back, after = forth < 0 ? 0 : redo.Count - forth;
            if (Math.Max(before, after) < 2) return;
            var far = before >= after ? undo[back] : redo[forth];
            kept -= far.Weight;
            far.Pack();
        }
    }

    // A version of the document, live or packed on another thread, so that no edit waits for it.
    // weight: what it keeps in memory beyond the step after it, in layers
    private sealed class Step(StudioDocument document, int weight)
    {
        private StudioDocument? live = document;
        private Task<byte[]>? packed;
        private string? name;   // given after it was packed

        public bool Live => live is not null;
        public int Weight => Live ? weight : 0;

        public void Pack()
        {
            var document = live!;
            live = null;
            packed = Task.Run(() =>
            {
                using var bytes = new MemoryStream();
                using (var zip = new ZLibStream(bytes, CompressionLevel.Fastest)) document.WriteTo(zip);
                return bytes.ToArray();
            });
        }

        public StudioDocument Read(StudioDocument near)
        {
            if (live is not null) return live;
            using var zip = new ZLibStream(new MemoryStream(packed!.GetAwaiter().GetResult()), CompressionMode.Decompress);
            var read = StudioDocument.Read(zip);
            return (name is null ? read : read.WithName(name)).Sharing(near);
        }

        public void Rename(string to, Func<StudioDocument, StudioDocument> renamed)
        {
            if (live is not null) live = renamed(live);
            else name = to;
        }
    }
}
