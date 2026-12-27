using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Model;

// A project of any size for the memory check and for desktop/Bench
internal static partial class Program
{
    static Document LargeProject(int pages, int perPage)
    {
        var template = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Versions", "home-no-envelope.json"));
        var layers = JsonNode.Parse(template)!["layers"]!.AsArray();
        var data = Document.Create(new CanvasSize(1280, 800), "Large").Snapshot();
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
        data.Remove("integrations");  // numbers of an edition: the earlier version has them on the elements
        // The sample's layers are of an earlier version, so the project is too
        data["offline"] = new JsonObject
        {
            ["enabled"] = false, ["page"] = new JsonObject { ["key"] = "offline", ["name"] = "Offline Page", ["objectId"] = 65535 }, ["layers"] = new JsonArray()
        };
        return Document.Read(Envelope(data, "jilo/3"));
    }

    static string Envelope(JsonObject data, string schema = "jilo/4") =>
        new JsonObject { ["schema"] = schema, ["document"] = data.DeepClone() }.ToJsonString();
}
