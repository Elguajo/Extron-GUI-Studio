using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;
using SkiaSharp;

namespace Editor.Windows;

// A project on the home page (05-074): its card, its line in the list and its row among the starred ones. The name is
// known at once, what is read from the disk comes later: a project may lie on a network that is slow or away.
public sealed class HomeFile(string path, string name, bool sample) : INotifyPropertyChanged
{
    private const double PictureWidth = 480, PictureHeight = 320;  // twice the card's

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Path { get; } = path;
    public string Name { get; } = name;
    public bool Sample { get; } = sample;
    public string Folder => Sample ? "" : System.IO.Path.GetDirectoryName(Path) ?? "";
    public string Tip => Sample ? Name : Path;
    public override string ToString() => Name;  // the lists of projects ask for it

    // null: not read yet, or it cannot be read
    public ImageSource? Picture { get; private set; }
    public string Panel { get; private set; } = "";
    // The touch panel's key, "" for a canvas of its own size; null when the file is not read or cannot be
    internal string? Kind { get; private set; }
    internal bool Known { get; private set; }  // read, or found unreadable
    public bool Gone { get; private set; }
    public bool Starred { get; private set; }
    internal DateTime? Written { get; private set; }

    // What stands under the name
    public string Note => Gone ? Loc.T("FileGone") : Sample ? Panel : Written is { } written ? Edited(written, DateTime.Now) : "";
    public string StarTip => Loc.T(Starred ? "Unstar" : "Star");
    // What a screen reader says for the star: which project's
    public string StarName => $"{StarTip}: {Name}";
    public Visibility StarSeen => Sample ? Visibility.Collapsed : Visibility.Visible;

    public static string Edited(DateTime written, DateTime now)
    {
        var (unit, count) = HomePage.Ago(written, now);
        return Loc.Format("Edited" + unit, unit == AgoUnit.Date ? written : count);
    }

    // What the disk holds. Read away from the window's thread; the picture is drawn on it.
    internal sealed record Look(DateTime? Written, Document? Document);

    internal static Look Read(string path)
    {
        try
        {
            if (!File.Exists(path)) return new(null, null);
            var written = File.GetLastWriteTime(path);
            // A damaged project or a newer version's has no picture; what is wrong with it is said when it is opened
            try { return new(written, ProjectFile.Peek(path)); }
            catch (Exception ex) when (EditorWindow.FileError(ex)) { return new(written, null); }
        }
        catch (Exception ex) when (EditorWindow.FileError(ex)) { return new(null, null); }
    }

    // open: the project as it is in its tab, newer than the file. The document alone: what the editor shows meanwhile, as a
    // button in Feedback (05-079), is not the project's look
    internal void Show(Look look, Document? open, Func<Document, string> panel)
    {
        (Written, Gone, Known) = (look.Written, look.Written is null, true);
        try
        {
            var session = (open ?? look.Document) is { } document ? new EditorSession(document) : null;
            Picture = session is null ? null : Draw(session);
            Panel = session is null ? "" : panel(session.Document);
            Kind = session is null ? null : Edition.PresetOf(session.Document) ?? "";
        }
        catch (Exception ex) when (EditorWindow.FileError(ex)) { (Picture, Panel, Kind) = (null, "", null); }
        Tell();
    }

    internal void Star(bool starred)
    {
        Starred = starred;
        Tell();
    }

    // Everything: the language may have changed too
    internal void Tell() => PropertyChanged?.Invoke(this, new(null));

    // The first page a panel shows, without the editor's frames
    private static BitmapSource Draw(EditorSession session)
    {
        var size = session.Size;
        double scale = Math.Min(1, Math.Min(PictureWidth / size.Width, PictureHeight / size.Height));
        int width = Math.Max(1, (int)Math.Round(size.Width * scale)), height = Math.Max(1, (int)Math.Round(size.Height * scale));
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Scale((float)width / size.Width, (float)height / size.Height);
            CanvasRenderer.DrawScreen(canvas, session, session.Screen(session.StartPage ?? session.Screens[0].Key), size);
        }
        var pixels = new byte[bitmap.ByteCount];
        Marshal.Copy(bitmap.GetPixels(), pixels, 0, pixels.Length);
        var picture = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, bitmap.RowBytes);
        picture.Freeze();
        return picture;
    }
}

// As many cards in a row as fit, all of one width
public sealed class CardGrid : System.Windows.Controls.Primitives.UniformGrid
{
    protected override Size MeasureOverride(Size constraint)
    {
        Columns = HomePage.Columns(constraint.Width);
        return base.MeasureOverride(constraint);
    }
}
