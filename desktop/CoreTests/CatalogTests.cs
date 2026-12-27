using System.Text.Json.Nodes;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;

// 05-008, step 8: the rules of each control kind in one place
internal static partial class Program
{
    static void CheckCatalog()
    {
        // Every edit checks every layer, so the question costs no memory. It took 56 bytes, 0.3 MB per edit at 3000 layers
        _ = ControlCatalog.Find("slider");
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) _ = ControlCatalog.Find(i % 2 == 0 ? "slider" : "gauge");
        bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        Check(bytes == 0, $"catalog: finding a kind allocates nothing ({bytes} bytes for 1000)");
        Check(ControlCatalog.All.Select(kind => kind.Key).SequenceEqual(["button", "label", "shape", "slider"]) && ControlCatalog.Find("gauge") is null,
            "catalog: the four kinds under the keys the files keep");
        Check(ControlCatalog.All.All(kind => LayerPainters.Knows(kind.Key)) && !LayerPainters.Knows("gauge"), "catalog: the canvas has a painter for every kind");
        foreach (var kind in ControlCatalog.All)
        {
            var session = new EditorSession(Document.Create("landscape", "Room"));
            string key = session.AddLayer(kind.Key, new PixelRect(10, 10, kind.Width, kind.Height));
            var data = session.Layer(key)!.Data;
            // Only what a new control leaves out may be missing: a button has no corner radius until it gets one
            var missing = kind.Properties.Keys.Where(path => path.Split('.').Aggregate((JsonNode?)data, (node, part) => (node as JsonObject)?[part]) is null).ToList();
            Check(!data.AsObject().ContainsKey("integrations") && !data.AsObject().ContainsKey("objectId") && (data["states"] is not null) == kind.HasStates &&
                missing.SequenceEqual(kind.Key == "button" ? ["native.radius"] : Array.Empty<string>()),
                $"catalog: a new {kind.Key} has what its rules say");
            session.SetMode(EditorMode.Logic);
            session.StartTry();
            session.TryPress(12, 12);
            Check((session.Pressed == key) == (kind.RunsLinks || kind.SetsValue) && (session.SliderValue(key) != 0.5) == kind.SetsValue,
                $"catalog: Try treats a {kind.Key} by its rules");
        }
    }
}
