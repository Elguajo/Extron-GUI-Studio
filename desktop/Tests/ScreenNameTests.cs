using System.IO;
using System.Text.Json.Nodes;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

// 05-102: the names of screens standing one under another
internal static partial class Program
{
    static void CheckScreenNames()
    {
        static StudioDocument Sample(string name) => StudioDocument.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", name + ".json")));
        foreach (string name in new[] { "Boardroom", "Restaurant" })
        {
            CheckNames(Sample(name), name);
            // In a low window as well every screen keeps its name, whichever is the current one
            var low = new EditorSession(Sample(name));
            low.SetMode(EditorMode.Logic);
            low.ArrangeScreens();
            var seen = SceneLayout.Fit(low, 1100, 480, new Insets(0, 40, 0, 60));
            Check(low.Screens.All(current => { low.ShowScreen(current.Key); return SceneLayout.Place(low) is var all && all.All(at => SceneLayout.NameLift(low, seen, all, at) is not null); }),
                $"names, {name} at {seen.Scale:P0}: every screen has its name in a low window");
        }


        // Home opens seven pages: they stand in one column, and the map is seen small
        var many = Sample("Audio");
        for (int i = 1; i <= 6; i++)
        {
            var page = many.AddPage($"Room {i}");
            many = page.Document.AddLink("open-audio", ControlEvent.Press, StudioAction.Navigate, page.Key).Document;
        }
        CheckNames(many, "eight in a column");
    }

    // The map laid out by the links and seen whole. Another name on a screen must leave the others and the frame of the
    // current one as they were, whichever screen is the current one, and a name is taken by the mouse where it is drawn.
    static void CheckNames(StudioDocument document, string about)
    {
        const int width = 1100, height = 600;
        var laid = new EditorSession(document);
        laid.SetMode(EditorMode.Logic);
        laid.ArrangeScreens();
        var camera = SceneLayout.Fit(laid, width, height, new Insets(0, 40, 0, 60));
        var placed = SceneLayout.Place(laid);
        SKRect Around(Placed at, float by)
        {
            var a = camera.ToView(at.X, at.Y);
            return SKRect.Inflate(SKRect.Create(a.X, a.Y, (float)(laid.Size.Width * camera.Scale), (float)(laid.Size.Height * camera.Scale)), by, by);
        }

        var covered = new List<string>();
        foreach (var active in placed)
        {
            using var one = Drawn(laid.Document, active.Screen.Key);
            foreach (var named in placed)
            {
                using var other = Drawn(Renamed(laid.Document, named.Screen.Key), active.Screen.Key);
                foreach (var at in placed)
                {
                    var room = SKRectI.Ceiling(Around(at, at == active ? (float)SceneLayout.FrameRoom(camera) + 2 : 0));
                    bool same = true;
                    for (int y = Math.Max(0, room.Top); same && y < Math.Min(height, room.Bottom); y++)
                        for (int x = Math.Max(0, room.Left); same && x < Math.Min(width, room.Right); x++) same = one.GetPixel(x, y) == other.GetPixel(x, y);
                    if (!same) covered.Add($"{named.Screen.Name} on {at.Screen.Name}, {active.Screen.Name} current");
                }
            }
        }
        Check(covered.Count == 0, $"names, {about} at {camera.Scale:P0}: none covers a screen or the frame of the current one{(covered.Count > 0 ? ": " + covered[0] : "")}");

        var wrong = placed.Where(at => Around(at, -1) is var inside && Enumerable.Range(0, (int)inside.Height)
            .Any(y => SceneLayout.NameAt(laid, camera, inside.MidX, inside.Top + y) is not null)).Select(at => at.Screen.Name).ToList();
        Check(wrong.Count == 0, $"names, {about}: no name is taken through a screen{(wrong.Count > 0 ? ": " + wrong[0] : "")}");

        static StudioDocument Renamed(StudioDocument document, string screen)
        {
            var file = JsonNode.Parse(document.Serialize())!;
            var data = file["document"]!;
            var pages = data["pages"]!.AsArray().Concat(data["popups"]!.AsArray()).Append(data["offline"]).Select(one => one!["page"]!);
            pages.First(page => (string)page["key"]! == screen)["name"] = "MWMWMWMWMW";
            return StudioDocument.Read(file.ToJsonString());
        }
        static SKBitmap Drawn(StudioDocument document, string active)
        {
            var session = new EditorSession(document);
            session.SetMode(EditorMode.Logic);
            session.ShowScreen(active);
            return Render(session, EditorMode.Logic, width, height, SceneLayout.Fit(session, width, height, new Insets(0, 40, 0, 60)));
        }
    }
}
