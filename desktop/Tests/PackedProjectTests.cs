using System.IO;
using System.Text;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;

internal static partial class Program
{
    // 05-116: a packed .sgdl in the window: shown and edited as any project, saved only as a copy
    static void CheckPackedProject(string dir)
    {
        string file = Path.Combine(dir, "Packed.sgdl"), copy = Path.Combine(dir, "Packed-copy.jilo"), plain = Path.Combine(dir, "Plain.sgdl");
        byte[] bytes = Pack(("project.json", Encoding.UTF8.GetBytes(ComponentInstanceFixture)));
        File.WriteAllBytes(file, bytes);
        File.WriteAllText(plain, ComponentInstanceFixture);

        // The home page
        byte[] Picture(string path)
        {
            var card = new HomeFile(path, "Packed", sample: false);
            card.Show(HomeFile.Read(path), null, _ => "");
            var picture = (BitmapSource)card.Picture!;
            var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4];
            picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
            return pixels;
        }
        Check(Picture(file).SequenceEqual(Picture(plain)), "packed project: its card has the picture of the plain project");

        var window = new EditorWindow(file);
        string Saved() => (string)((Button)window.FindName("StatusSave")).Content;
        var session = window.Session;
        Check(!window.WelcomeOpen && !window.Modified && session.Document.Serialize() == ProjectFile.Peek(plain).Serialize() && Saved() == "Saves as a copy" && AppSettings.Current.LastProject == file,
            "packed project: opens as the plain one, the status bar says how it is saved");
        session.StartTry();
        session.TryPress(120, 90);
        Check(session.TryPage == "audio", "packed project: Try follows its link");
        session.TryRelease();
        session.StopTry();
        session.Select("open-audio");
        session.Nudge(3, 0);
        window.FlushDraft();
        Check(window.Modified && Saved() == "● Not saved" && Directory.GetFiles(dir, ".Packed.sgdl.*.draft").Length == 1, "packed project: an edit is kept in a draft");
        Reject(() => window.SaveProject(), "packed project: it is not saved over");
        Check(File.ReadAllBytes(file).SequenceEqual(bytes), "packed project: the file is as it was");
        string mine = session.Document.Serialize();
        window.SaveProject(copy);
        Check(!window.Modified && Saved() == "Saved" && window.Project!.File!.Path == copy && ProjectFile.Peek(copy).Serialize() == mine && Directory.GetFiles(dir, ".Packed.sgdl.*").Length == 0,
            "packed project: Save as gives a plain project with the edit and lets the package go");
        session.Nudge(1, 0);
        window.SaveProject();
        Check(ProjectFile.Peek(copy).Serialize() == window.Session.Document.Serialize() && File.ReadAllBytes(file).SequenceEqual(bytes), "packed project: the copy is then saved in place");
        window.Close();
    }
}
