using System.Text.Json.Nodes;
using Editor.Core.Editing;
using Editor.Core.Model;

internal static partial class Program
{
    static void CheckInstanceEditing(string root)
    {
        const string home = "open-audio", audio = "audio-home";
        var doc = Document.Read(ComponentInstanceFixture);
        static LayerView Layer(Document document, string key) => new EditorSession(document).Layer(key)!;
        static string State(Document document, string key, string role, string field) => Layer(document, key).Data["states"]![role]![field]!.GetValue<string>();

        var normal = doc.WithProperty(audio, "states.normal.text", "Back")
            .WithProperty(audio, "states.normal.fill", "008855");
        normal = Document.Read(normal.Serialize());
        Check(new[] { "normal", "feedback", "pressed" }.All(role => State(normal, audio, role, "text") == "Back" && State(normal, audio, role, "fill") == "#008855") &&
            State(normal, home, "normal", "text") == "Audio", "instance inspector: normal text and fill become instance-wide overrides");
        var feedback = normal.WithProperty(audio, "states.feedback.text", "Active")
            .WithProperty(audio, "states.pressed.fill", "#FF8800")
            .WithProperty(audio, "states.normal.text", "Return");
        feedback = Document.Read(feedback.Serialize());
        Check(State(feedback, audio, "normal", "text") == "Return" && State(feedback, audio, "feedback", "text") == "Active" &&
            State(feedback, audio, "pressed", "text") == "Return" && State(feedback, audio, "pressed", "fill") == "#FF8800" &&
            State(feedback, audio, "feedback", "fill") == "#008855", "instance inspector: state-specific overrides survive normal edits and reopening");
        var withNormalState = JsonNode.Parse(ComponentInstanceFixture)!;
        withNormalState["document"]!["pages"]![1]!["layers"]![0]!["overrides"] = JsonNode.Parse("""{"states":{"normal":{"text":"Local"}}}""");
        var replaceNormal = Document.Read(withNormalState.ToJsonString()).WithProperty(audio, "states.normal.text", "New");
        Check(State(Document.Read(replaceNormal.Serialize()), audio, "normal", "text") == "New" && State(replaceNormal, audio, "pressed", "text") == "New",
            "instance inspector: a normal edit replaces a previous state-specific value for the same property");

        var clip = LayerClip.Read(doc.TakeLayers([home], "same-editor").Write())!;
        var styled = doc.WithStyleFill("primary", "#008855");
        var homePaste = styled.PasteLayers(clip, ["home"], 24, 0, home: true);
        var copied = homePaste.Keys.Single();
        Check(Layer(homePaste.Document, copied).Data["component"]?.GetValue<string>() == "nav-button" &&
            State(homePaste.Document, copied, "normal", "text") == "Audio" && State(homePaste.Document, copied, "normal", "fill") == "#008855" &&
            State(homePaste.Document.WithStyleFill("primary", "#FF8800"), copied, "normal", "fill") == "#FF8800",
            "instance clipboard: a same-project paste preserves the reference and resolves the current definition");
        var group = Document.Read(homePaste.Document.WithProperties([home, copied], "states.normal.text", "Group").Serialize());
        Check(State(group, home, "normal", "text") == "Group" && State(group, copied, "normal", "text") == "Group" &&
            State(group, audio, "normal", "text") == "Home", "instance inspector: changing a multi-selection writes an override on each selected instance");

        var plain = Document.Create("wide", "Plain");
        var foreignPaste = plain.PasteLayers(clip, ["page-1"]);
        var foreignKey = foreignPaste.Keys.Single();
        var detached = Document.Read(foreignPaste.Document.Serialize());
        Check(Layer(detached, foreignKey).Data["component"] is null && Layer(detached, foreignKey).Data["overrides"] is null &&
            State(detached, foreignKey, "normal", "text") == "Audio" && State(detached, foreignKey, "normal", "fill") == "#2458CE",
            "instance clipboard: a legacy project gets a standalone button with the copied appearance");
        var otherPaste = styled.PasteLayers(clip, ["audio"]);
        var otherKey = otherPaste.Keys.Single();
        var other = Document.Read(otherPaste.Document.Serialize()).WithStyleFill("primary", "#FF8800");
        Check(Layer(other, otherKey).Data["component"] is null && State(other, otherKey, "normal", "fill") == "#2458CE" &&
            State(other, audio, "normal", "fill") == "#FF8800", "instance clipboard: a foreign project with the same component key still gets a standalone copy");

        var source = plain.AddLayer("page-1", "button", new PixelRect(0, 0, 160, 48));
        var legacy = JsonNode.Parse(source.Document.Serialize())!;
        var oldLayer = legacy["document"]!["pages"]![0]!["layers"]![0]!;
        oldLayer["component"] = "external";
        var legacyEdit = Document.Read(legacy.ToJsonString()).WithProperty(source.Key, "states.normal.text", "Changed");
        var legacyClip = LayerClip.Read(legacyEdit.TakeLayers([source.Key], "old").Write())!;
        var legacyPaste = plain.PasteLayers(legacyClip, ["page-1"]);
        Check(Layer(legacyPaste.Document, legacyPaste.Keys.Single()).Data["component"]?.ToString() == "external",
            "instance clipboard: an opaque version 4 field survives editing and pasting in version 4");
        foreach (string role in new[] { "normal", "pressed", "feedback" })
            oldLayer["states"]![role]!.AsObject().Remove("fill");
        var noFill = Document.Read(legacy.ToJsonString()).LookOf(source.Key);
        var stillLinked = doc.WithLook([audio], noFill).WithStyleFill("primary", "#112233");
        Check(State(stillLinked, audio, "normal", "fill") == "#112233",
            "instance appearance: missing fill in a pasted look retains inheritance");
        var looks = source.Document.WithProperty(source.Key, "states.normal.fill", "#112233")
            .WithProperty(source.Key, "states.feedback.fill", "#445566")
            .WithProperty(source.Key, "states.pressed.fill", "#778899")
            .WithProperty(source.Key, "states.normal.textColor", "#ABCDEF");
        var pastedLook = Document.Read(doc.WithLook([audio], looks.LookOf(source.Key)).Serialize());
        pastedLook = pastedLook.WithStyleFill("primary", "#FF8800").WithComponentText("nav-button", "Return");
        Check(Layer(pastedLook, audio).Data["component"]?.GetValue<string>() == "nav-button" &&
            State(pastedLook, audio, "normal", "fill") == "#112233" && State(pastedLook, audio, "feedback", "fill") == "#445566" &&
            State(pastedLook, audio, "pressed", "fill") == "#778899" && State(pastedLook, audio, "normal", "textColor") == "#ABCDEF" &&
            State(pastedLook, audio, "normal", "text") == "Return" && State(pastedLook, home, "normal", "fill") == "#FF8800",
            "instance appearance: paste look keeps the link, role colours and inherited text after reopening and changing the definitions");
    }
}
