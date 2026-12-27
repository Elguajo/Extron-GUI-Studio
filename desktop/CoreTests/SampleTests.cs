using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;

internal static partial class Program
{
    // The project in the README's pictures (05-047): it must open clean, and its own buttons must reach every screen.
    static void CheckRestaurant()
    {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Restaurant.json"));
        var document = StudioDocument.Read(text);
        var session = new EditorSession(document);
        var state = new StatusModel(session).Read();
        Check(state is { Errors: 0, Warnings: 0 } && document.Behavior!.Issues.Count == 0, "Restaurant opens without problems");
        Check(JsonNode.DeepEquals(StudioDocument.Read(document.Serialize()).Snapshot(), document.Snapshot()), "Restaurant survives saving and reopening");

        session.StartTry();
        // A press in the middle of the control, as a finger does it
        string Tap(string key)
        {
            var layer = session.Layer(key)!;
            session.TryPress(layer.X + layer.Width / 2, layer.Y + layer.Height / 2);
            session.TryRelease();
            return $"{session.TryPage}/{session.TryPopup}";
        }
        string walk = string.Join(" ", new[]
        {
            "open-audio", "hall-to-terrace", "terrace-to-hall", "hall-main", "open-video", "wall-left-choose", "inputs-close",
            "wall-right-choose", "input-3", "wall-main", "open-scenes", "scenes-main"
        }.Select(Tap));
        Check(walk == "hall/ terrace/ hall/ home/ wall/ wall/inputs wall/ wall/inputs wall/ home/ scenes/ home/",
            $"Restaurant's buttons open every screen in Try: {walk}");
    }
}
