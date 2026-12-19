using System.IO;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
using Extron.Studio.Windows;
using SkiaSharp;

// 04-003: the editor's canvas over Home. Input → expected result as written in docs/history/04-003-home-canvas.md.
internal static partial class Program
{
    static void CheckEditor(StudioDocument home)
    {
        // Settings of this run go to a temporary file, never to the user's profile
        var settingsDir = Directory.CreateTempSubdirectory("StudioSettings-");
        string settingsPath = Path.Combine(settingsDir.FullName, "settings.json");
        Environment.SetEnvironmentVariable("EXTRON_STUDIO_SETTINGS", settingsPath);
        var fresh = AppSettings.Load(settingsPath);
        Check(fresh.Language == "en" && fresh.DottedGrid && fresh.HoverOutline && !fresh.ReopenLast,
            "settings default to English, dotted grid and hover outline on");
        new AppSettings { Language = "ru", DottedGrid = false, ReopenLast = true, LastProject = "C:\\x.json" }.Save(settingsPath);
        var kept = AppSettings.Load(settingsPath);
        Check(kept.Language == "ru" && !kept.DottedGrid && kept.ReopenLast && kept.LastProject == "C:\\x.json" &&
            !File.Exists(settingsPath + ".tmp"), "settings survive a restart");
        File.WriteAllText(settingsPath, "{ broken");
        Check(AppSettings.Load(settingsPath).Language == "en", "a broken settings file gives the defaults");
        File.Delete(settingsPath);

        string before = home.Serialize();
        var session = new EditorSession(home);
        Check(session.Screens.Count == 1 && string.Join(",", session.Screens[0].Layers.Select(l => l.Key)) == "card,title,mute,volume",
            "editor reads Home: one page, four layers in order");
        var page = session.Screens[0];
        Check(EditorSession.HitTest(page, 150, 250) == "mute" && EditorSession.HitTest(page, 100, 100) == "card" &&
            EditorSession.HitTest(page, 10, 10) == null, "click picks the front layer under the point, empty field none");

        // Design: Home drawn at panel scale, the layers where their rect says
        using (var bitmap = Render(session, EditorMode.Design))
        {
            Check(Near(bitmap.GetPixel(10, 10), "#122036") && Near(bitmap.GetPixel(100, 300), "#1D2D45") &&
                Near(bitmap.GetPixel(120, 280), "#284266"), "canvas draws page background, Card and Mute at their places");
        }
        using (var plain = Render(session, EditorMode.Design, camera: new Camera(0.25, 900, 600)))
        using (var dotted = Render(session, EditorMode.Design, camera: new Camera(0.25, 900, 600), dots: true))
            Check(Near(plain.GetPixel(9, 9), "#131416") && dotted.GetPixel(9, 9).Red > plain.GetPixel(9, 9).Red + 3,
                "dotted grid draws PopkaStudio's dots on the field");
        session.Select("mute");
        using (var bitmap = Render(session, EditorMode.Design))
        {
            var frame = bitmap.GetPixel(112, 250);
            Check(frame.Blue > 200 && frame.Blue > frame.Red + 100, "selected Mute gets the accent frame");
        }

        session.SetMode(EditorMode.Logic);
        Check(session.Mode == EditorMode.Logic && session.Selection == "mute", "Design → Logic keeps the selected layer");
        session.StartTry();
        session.TryPress(150, 250);
        Check(session.Trying && session.TryPage == "home" && session.Pressed == "mute", "Try from Logic: Mute pressed under the finger");
        using (var bitmap = Render(session, EditorMode.Logic))
            Check(Near(bitmap.GetPixel(120, 280), "#3B5780"), "pressed Mute drawn in its Pressed state");
        session.TryRelease();
        session.TryPress(330 + 440 * 0.25, 250);
        session.TryRelease();
        Check(Math.Abs(session.SliderValue("volume") - 0.25) < 0.01, "Try moves Volume to the touched value");
        session.StopTry();
        Check(!session.Trying && session.Mode == EditorMode.Logic && session.Selection == "mute" && home.Serialize() == before,
            "leaving Try returns to Logic with Mute selected, document unchanged");

        // A project with links: Try runs them; Logic draws the arrows
        var audio = StudioDocument.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json")));
        string original = audio.Serialize();
        var flow = new EditorSession(audio);
        Check(string.Join(",", flow.BehaviorOf("open-audio").Select(EditorWindow.Describe)) == "Press → Audio" &&
            string.Join(",", flow.BehaviorOf("close-volume").Select(EditorWindow.Describe)) == "Release → hide Volume",
            "Design shows the button's behavior line in English by default");
        Loc.Instance.Language = "ru";
        Check(EditorWindow.Describe(flow.BehaviorOf("close-volume")[0]) == "Release → скрыть Volume" && Loc.T("Open") == "Открыть…",
            "Russian switches without a restart");
        Loc.Instance.Language = "en";
        Check(Loc.Keys.All(Loc.Complete), "every interface text has English and Russian");
        flow.StartTry();
        flow.TryPress(150, 250);
        flow.TryRelease();
        Check(flow.TryPage == "audio", "Try: Press on Audio opens the Audio page");
        flow.TryPress(150, 250);
        Check(flow.TryPopup == "volume", "Try: Press on Volume shows the popup");
        flow.TryRelease();
        flow.TryPress(30, 30);
        Check(flow.TryPopup == "volume", "Try: Close acts on Release, not Press");
        flow.TryRelease();
        Check(flow.TryPopup is null && audio.Serialize() == original, "Try: Release on Close hides the popup, document unchanged");
        flow.StopTry();
        flow.ShowScreen("audio");
        flow.StartTry();
        Check(flow.TryPage == "audio", "Try starts on the page shown in Design");
        flow.StopTry();
        flow.SetMode(EditorMode.Logic);
        Check(SceneLayout.Place(flow).Count == 3, "Logic places every page and popup");
        using (var bitmap = Render(flow, EditorMode.Logic, 1600, 500))
        {
            int accent = 0;
            for (int y = 0; y < bitmap.Height; y++)
                for (int x = 0; x < bitmap.Width; x++)
                    if (Near(bitmap.GetPixel(x, y), "#4C8DFF", 40)) accent++;
            Check(accent > 100, $"Logic draws the links ({accent} accent pixels)");
        }

        var window = new EditorWindow();
        Check(window.Session.Screens.Count == 1 && window.Session.Mode == EditorMode.Design && Loc.Instance.Language == "en",
            "editor window opens Home in Design, in English");

        var export = (System.Windows.Controls.Button)window.FindName("ExportButton");
#if COMMUNITY
        Check(!export.IsEnabled && export.ToolTip?.ToString()?.Contains("ExporterKit") == true,
            "Community explains why export is disabled");
#else
        Check(export.IsEnabled, "export available with ExporterKit");
#endif
        window.Close();
        settingsDir.Delete(true);
    }

    // Design and Try at panel scale (1 px = 1 panel px); Logic fitted into the given view.
    static SKBitmap Render(EditorSession session, EditorMode mode, int width = 1280, int height = 800, Camera? camera = null, bool dots = false)
    {
        var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        camera ??= mode == EditorMode.Logic && !session.Trying
            ? SceneLayout.Fit(session, width, height, new Insets(0, 0, 0, 0))
            : new Camera(1, 0, 0);
        CanvasRenderer.Draw(canvas, session, camera.Value, null, dots);
        return bitmap;
    }

    static bool Near(SKColor color, string expected, int tolerance = 3)
    {
        var e = SKColor.Parse(expected);
        return Math.Abs(color.Red - e.Red) <= tolerance && Math.Abs(color.Green - e.Green) <= tolerance && Math.Abs(color.Blue - e.Blue) <= tolerance;
    }
}
