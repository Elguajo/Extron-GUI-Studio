using System.IO.Compression;
using System.Text;

namespace Extron.Studio.Core;

// Undo and redo like PopkaStudio's state.js: a step is the whole document before an edit, kept as its JSON like
// PopkaStudio's string, and compressed: a live document of 3000 layers takes about 4.3 MB, so 200 steps took 866 MB
// (03-003). Undo reads the step back with the usual checks. Selection and the open screen belong to the UI.
public sealed class EditHistory
{
    private const int Limit = 200;
    private static readonly TimeSpan Series = TimeSpan.FromMilliseconds(1500);
    private readonly List<byte[]> undo = [];
    private readonly Stack<byte[]> redo = new();
    private readonly TimeProvider clock;
    private string? lastKey;
    private long lastAt;
    private StudioDocument? gestureStart;

    public EditHistory(StudioDocument document, TimeProvider? clock = null)
    {
        Current = document;
        this.clock = clock ?? TimeProvider.System;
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
            if (key is null || key != lastKey || clock.GetElapsedTime(lastAt, now) >= Series) Push(Current);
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
        if (!start.SameAs(Current)) Push(start);
    }

    public bool Undo()
    {
        if (gestureStart is not null) EndGesture();
        if (undo.Count == 0) return false;
        redo.Push(Pack(Current));
        Current = Unpack(undo[^1]);
        undo.RemoveAt(undo.Count - 1);
        lastKey = null;
        return true;
    }

    public bool Redo()
    {
        if (gestureStart is not null) EndGesture();
        if (redo.Count == 0) return false;
        undo.Add(Pack(Current));
        Current = Unpack(redo.Pop());
        lastKey = null;
        return true;
    }

    // The project's name follows its file and is no edit: every step gets it, so no undo brings the old one back.
    public void Rename(string name)
    {
        if (gestureStart is not null) EndGesture();
        Current = Current.WithName(name);
        for (int i = 0; i < undo.Count; i++) undo[i] = Pack(Unpack(undo[i]).WithName(name));
        var steps = redo.Reverse().Select(step => Pack(Unpack(step).WithName(name))).ToList();
        redo.Clear();
        foreach (var step in steps) redo.Push(step);
    }

    private void Push(StudioDocument document)
    {
        undo.Add(Pack(document));
        if (undo.Count > Limit) undo.RemoveAt(0);
        redo.Clear();
    }

    private static byte[] Pack(StudioDocument document)
    {
        using var packed = new MemoryStream();
        using (var zip = new ZLibStream(packed, CompressionLevel.Fastest)) document.WriteTo(zip);
        return packed.ToArray();
    }

    private static StudioDocument Unpack(byte[] step)
    {
        using var zip = new ZLibStream(new MemoryStream(step), CompressionMode.Decompress);
        using var reader = new StreamReader(zip, Encoding.UTF8);
        return StudioDocument.Read(reader.ReadToEnd());
    }
}
