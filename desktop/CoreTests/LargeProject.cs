using System.IO;
using System.Text.Json.Nodes;
using Extron.Studio.Core;

// A project of any size for the memory check and for desktop/Bench
internal static partial class Program
{
    static StudioDocument LargeProject(int pages, int perPage)
    {
        var template = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Home.json"));
        var layers = JsonNode.Parse(template)!["layers"]!.AsArray();
        var data = StudioDocument.Create("tlp-pro-1025m", "Large").Snapshot();
        var list = data["pages"]!.AsArray();
        list.Clear();
        int objectId = 1, controlId = 1;
        for (int p = 1; p <= pages; p++)
        {
            var screen = new JsonArray();
            for (int l = 1; l <= perPage; l++)
            {
                var layer = layers[l % layers.Count]!.DeepClone().AsObject();
                layer["key"] = $"p{p}-l{l}";
                // Different names, texts and places, as in a real project, so compression is not flattered.
                layer["name"] = $"{layer["name"]} {p}.{l}";
                layer["rect"]![0] = (l * 37 + p * 11) % 1000;
                layer["rect"]![1] = (l * 53 + p * 7) % 600;
                if (layer["text"] is not null) layer["text"] = $"Zone {p} label {l}";
                foreach (var state in layer["states"]?.AsObject() ?? new JsonObject())
                    state.Value!["text"] = $"{state.Key} {p}.{l}";
                layer["objectId"] = objectId++;
                if (layer["controlId"] is not null) layer["controlId"] = controlId++;
                screen.Add(layer);
            }
            list.Add(new JsonObject
            {
                ["page"] = new JsonObject { ["key"] = $"p{p}", ["name"] = $"Page {p}", ["objectId"] = objectId++ },
                ["layers"] = screen
            });
        }
        data["startPage"] = "p1";
        return StudioDocument.Read(Envelope(data));
    }

    static string Envelope(JsonObject data) =>
        new JsonObject { ["schema"] = "extron-studio/2", ["document"] = data.DeepClone() }.ToJsonString();
}
