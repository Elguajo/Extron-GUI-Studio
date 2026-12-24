using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
using Extron.Studio.Core.Panels;

namespace Extron.Studio.Windows;

// A tab of the top bar as it is drawn. By itself it is the start screen's.
public class WindowTab : INotifyPropertyChanged
{
    private bool current, modified, closes = true;
    private double width = TabRow.Full;

    public event PropertyChangedEventHandler? PropertyChanged;

    public virtual string Name => Loc.T("StartScreen");
    public virtual string Tip => Name;
    // What a screen reader says: the dot has no words
    public string Spoken => Modified ? Loc.Format("UnsavedTab", Name) : Name;

    public bool Current { get => current; internal set => Set(ref current, value); }
    public bool Modified { get => modified; internal set { if (Set(ref modified, value)) Tell(nameof(Spoken)); } }
    // The last start screen has nothing behind it
    public bool Closes { get => closes; internal set => Set(ref closes, value); }
    public double Width { get => width; internal set { if (Set(ref width, value)) Tell(nameof(Roomy)); } }
    // There is a place for the cross
    public bool Roomy => Width >= TabRow.Roomy;

    // The file or the language changed
    internal void Rename()
    {
        Tell(nameof(Name));
        Tell(nameof(Tip));
        Tell(nameof(Spoken));
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Tell(name);
        return true;
    }

    private void Tell(string name) => PropertyChanged?.Invoke(this, new(name));
}

// A project open in the window (05-054): its file, its session with the history and the selection, and the view it was
// left at. The window works with one at a time, so the others cannot change. A new one has no file until it is saved:
// it is "Untitled", and its unsaved work is kept in Spare, a file among Studio's own.
public sealed class ProjectTab : WindowTab
{
    internal ProjectTab(ProjectFile file, EditorSession session, bool copyOnly)
    {
        (File, Session, CopyOnly) = (file, session, copyOnly);
        Observed = session.Document;
    }

    // number tells several new projects apart; spare: what an ended Studio left of one
    internal ProjectTab(EditorSession session, int number, ProjectFile? spare = null)
    {
        (Session, Number, Spare) = (session, number, spare);
        Observed = session.Document;
        Restored = Modified = spare is not null;
    }

    public ProjectFile? File { get; private set; }
    internal int Number { get; }
    internal ProjectFile? Spare { get; set; }
    // Nothing on disk is this project's own yet, so it stays unsaved whatever is undone
    internal bool Restored { get; private set; }
    public EditorSession Session { get; internal set; }
    internal StudioDocument Observed { get; set; }
    internal bool CopyOnly { get; set; }
    internal bool StaleDraft { get; set; }
    internal bool DraftWarning { get; set; }
    internal Camera View { get; set; } = new(1, 0, 0);
    internal bool Fitted { get; set; } = true;

    public override string Name
    {
        get
        {
            if (File is null) return Number > 1 ? $"{Loc.T("Untitled")} {Number}" : Loc.T("Untitled");
            string name = Path.GetFileNameWithoutExtension(File.Path);
            return name.EndsWith(".studio", StringComparison.OrdinalIgnoreCase) ? name[..^7] : name;
        }
    }

    public override string Tip => File?.Path ?? Loc.Format("UntitledTip", Name);
    // The file as questions and the title call it
    internal string FileName => File is null ? Name : Path.GetFileName(File.Path);
    internal bool Changed => File?.IsModified(Session.Document) ?? (Restored || Session.Edited);

    internal void Use(ProjectFile next)
    {
        File = next;
        Restored = false;
        Rename();
    }
}
