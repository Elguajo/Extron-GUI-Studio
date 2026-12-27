using System.IO;
using Editor.Core;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;

internal static partial class Program
{
    static void CheckJilo(string dir)
    {
        var home = new EditorWindow(null);
        Check(home.Title == Edition.Name && home.WelcomeOpen, "Jilo Home");
        Check(!home.MainMenu.All().Any(x => x.Command.Id == "ExportCommand"), "no vendor export");
        Check(!StudioDocument.Profiles.Keys.Any(key => key.StartsWith("tlp-")), "neutral sizes");
        home.NewProject("wide");
        Check(home.Session.Size == new PanelSize(1920,1080), "device-free full HD preset");
        home.Close();
        foreach (string file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Samples")))
        {
            var w = new EditorWindow(file);
            w.Measure(new System.Windows.Size(1280,800));
            var s = w.Session;
            string original = s.Document.Serialize();
            Check(w.CommandOf("LogicCommand").Run() && s.Mode == EditorMode.Logic, "Logic " + file);
            Check(w.CommandOf("TryCommand").Run() && s.Trying, "Try");
            Check(w.CommandOf("TryCommand").Run() && !s.Trying && s.Mode == EditorMode.Logic, "return to Logic");
            Check(w.CommandOf("DesignCommand").Run() && s.Mode == EditorMode.Design && original == s.Document.Serialize(), "Design unchanged");
            string path = Path.Combine(dir, Path.GetFileName(file) + ".jilo");
            using (ProjectFile.Create(path, s.Document)) { }
            using (var copy = ProjectFile.Open(path))
                Check(copy.Saved.Serialize() == original, "Jilo copy and reopen " + file);
            w.Close();
        }
    }
}
