using System.IO;
using System.Text.Json.Nodes;
using Extron.Studio.Core;

internal static partial class Program
{
    // 02-006: profile, start page, Offline Page, button states and resource references in Studio/2.
    static void CheckDocumentModel(StudioDocument home)
    {
        var empty = StudioDocument.Create("tlp-pro-1025m", "Room");
        var data = empty.Snapshot();
        Check(empty.Size == new PanelSize(1280, 800) && empty.Behavior!.StartPage == "page-1" &&
            data["pages"]!.AsArray().Count == 1 && data["pages"]![0]!["page"]!["name"]!.GetValue<string>() == "Page 1" &&
            data["offline"]!["enabled"]!.GetValue<bool>() == false &&
            data["offline"]!["page"]!["name"]!.GetValue<string>() == "Offline Page" &&
            data["popups"]!.AsArray().Count == 0 && data["resources"]!.AsArray().Count == 0 &&
            data["links"]!.AsArray().Count == 0, "empty 1025M has one start page, Offline off, 1280 x 800");
        Check(string.Join(",", data.Select(field => field.Key)) == "profile,name,startPage,offline,pages,popups,resources,links",
            "Studio/2 fields in canonical order");

        string before = empty.Serialize();
        var audio = empty.AddPage("Audio");
        var edited = audio.Document.WithStartPage(audio.Key).WithOfflinePage(true);
        var reopened = StudioDocument.Read(edited.Serialize());
        var pages = reopened.Snapshot()["pages"]!.AsArray();
        Check(audio.Key == "page-2" && pages.Count == 2 && pages[1]!["page"]!["objectId"]!.GetValue<int>() == 2 &&
            reopened.Behavior!.StartPage == "page-2" && reopened.Behavior.StartPreview().Page == "page-2" &&
            reopened.Snapshot()["offline"]!["enabled"]!.GetValue<bool>() &&
            JsonNode.DeepEquals(reopened.Snapshot(), edited.Snapshot()) && empty.Serialize() == before,
            "start page and Offline Page survive save and reopen");
        Check(StudioDocument.Create("tlp-pro-300m-portrait", "Lectern").Size == new PanelSize(320, 480),
            "300M Portrait is 320 x 480");

        var linked = StudioDocument.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json")));
        string linkedBefore = linked.Serialize();
        Reject(() => edited.WithStartPage("missing"), "unknown start page");
        Reject(() => linked.WithStartPage("volume"), "popup cannot be the start page");
        Reject(() => edited.WithStartPage("offline"), "Offline Page cannot be the start page");
        Reject(() => edited.AddPage("Page 1"), "page name already taken");
        Reject(() => edited.AddPage("offline page"), "Offline Page name is reserved");
        Reject(() => edited.AddPage(" "), "page needs a name");
        Reject(() => StudioDocument.Create("tlp-pro-999", "Room"), "unknown profile on create");
        Check(edited.Serialize() == reopened.Serialize() && linked.Serialize() == linkedBefore,
            "rejected page edits leave documents unchanged");

        // Home in Studio/2: Mute keeps three states, an image resource and a reserved style reference.
        var upgraded = home.WithLinks([]).Snapshot();
        upgraded["resources"]!.AsArray().Add(new JsonObject
        {
            ["key"] = "mute-icon", ["file"] = "assets/mute-icon.png", ["resourceName"] = "Mute Icon.png"
        });
        var states = upgraded["pages"]![0]!["layers"]![2]!["states"]!;
        states["normal"]!["image"] = "mute-icon";
        states["feedback"]!["image"] = "mute-icon";
        states["feedback"]!["style"] = "alert";
        string text = Envelope(upgraded);
        var homeAgain = StudioDocument.Read(StudioDocument.Read(text).Serialize());
        var mute = homeAgain.Snapshot()["pages"]![0]!["layers"]![2]!;
        Check(homeAgain.Size == new PanelSize(1280, 800) &&
            JsonNode.DeepEquals(mute["states"], states) && mute["states"]!.AsObject().Count == 3 &&
            JsonNode.DeepEquals(homeAgain.Snapshot()["resources"], upgraded["resources"]) &&
            homeAgain.Snapshot()["pages"]![0]!["layers"]!.AsArray().Select(l => l!["key"]!.GetValue<string>())
                .SequenceEqual(["card", "title", "mute", "volume"]),
            "Home in Studio/2 keeps layer order, three Mute states, image and style references");

        RejectEdit(upgraded, d => d["profile"] = "tlp-pro-999", "unknown profile on read");
        RejectEdit(upgraded, d => d.Remove("offline"), "Studio/2 without Offline Page");
        RejectEdit(upgraded, d => d["offline"]!["enabled"] = "yes", "Offline flag must be true or false");
        RejectEdit(upgraded, d => Mute(d)["states"]!["normal"]!["image"] = "missing", "state image needs a known resource");
        RejectEdit(upgraded, d => d["resources"]!.AsArray().Add(new JsonObject
        {
            ["key"] = "mute-icon", ["file"] = "assets/other.png", ["resourceName"] = "Other.png"
        }), "duplicate resource key");
        RejectEdit(upgraded, d => d["resources"]![0]!["file"] = "../mute.png", "resource file must be assets/<name>.png");
        RejectEdit(upgraded, d => d["resources"]![0]!["resourceName"] = "mute.bmp", "resource name must be a PNG name");
        RejectEdit(upgraded, d => Mute(d)["states"]!.AsObject().Remove("pressed"), "button needs all three states");
        RejectEdit(upgraded, d => Mute(d)["states"]!["pressed"]!["name"] = "Normal", "state names are unique");
        RejectEdit(upgraded, d => Mute(d)["states"]!["normal"]!["style"] = 7, "style reference is a key");
        RejectEdit(upgraded, d => d["pages"]![0]!["page"]!["name"] = "Offline Page", "screen names are unique");
    }

    static JsonNode Mute(JsonObject data) => data["pages"]![0]!["layers"]![2]!;

    static string Envelope(JsonObject data) =>
        new JsonObject { ["schema"] = "extron-studio/2", ["document"] = data.DeepClone() }.ToJsonString();

    static void RejectEdit(JsonObject data, Action<JsonObject> edit, string message)
    {
        var copy = data.DeepClone().AsObject();
        edit(copy);
        Reject(() => StudioDocument.Read(Envelope(copy)), message);
    }
}
