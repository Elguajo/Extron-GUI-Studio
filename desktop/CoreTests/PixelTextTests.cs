using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;

// 05-104: two numbers with a sign between them in the fields of pixels
internal static partial class Program
{
    static void CheckPixelText(Document home)
    {
        foreach (var (text, value) in new[]
        {
            ("1280/4", 320), ("64+16", 80), ("100+24", 124), ("720-80", 640), ("172+8", 180), (" 12 * 3 ", 36), ("12×3", 36), ("90÷3", 30), ("90−30", 60),
            ("-40", -40), ("−40", -40), ("+8", 8), ("0112", 112), ("100*-2", -200), ("100--5", 105), ("-9/3", -3), ("0/7", 0), ("2147483647", int.MaxValue)
        })
            Check(PixelText.Read(text) == value && PixelText.Whole(text) == value, $"pixels: \"{text}\" is {value}");
        foreach (var (text, value) in new[] { ("1.5", 1.5), ("15,5", 15.5), ("-0.25", -0.25), ("−7,75", -7.75), ("10/4", 2.5), ("1280/3", 426.67), ("-5/2", -2.5), ("0.1+0.2", 0.3), ("1.5*3", 4.5) })
        {
            Check(PixelText.Read(text) == value, $"pixels: \"{text}\" is {Pixels.Text(value)}");
            Reject(() => PixelText.Whole(text), $"whole pixels: \"{text}\" is refused");
        }
        foreach (string text in new[] { "172/0", "", "+", "—", "1+2+3", "12px", "1.555", "1,280", ".5", "5.", "2*(3)", "50%", "2147483647+1", "99999999999", "8*99999999999" })
            Reject(() => PixelText.Read(text), $"pixels: \"{text}\" is refused");
        Reject(() => PixelText.Whole("1280/3"), "whole pixels: a part of a pixel is refused with both neighbours");
        try { PixelText.Whole("-5/2"); } catch (InvalidOperationException refused) { Check(refused.Message.Contains("-2.5") && refused.Message.Contains("-3 or -2"), "whole pixels: below zero the neighbours are in order"); }

        var session = new EditorSession(home);
        session.Select("mute");
        var card = new InspectorModel(session);
        var before = session.RectOf("mute");
        void Type(string field, string text) => card.Apply(card.Begin(field, "?")!, text);
        Type("W", "1280/4");
        Check(session.RectOf("mute") == before with { Width = 320 } && session.Undo() && session.RectOf("mute") == before && !session.CanUndo, "a field: 1280/4 in W is 320 and one step of undo");
        Type("X", $"{before.X}+0");
        Check(!session.CanUndo, "a field: the same number writes nothing");
        foreach (string bad in new[] { "172/0", "1/2", "10-20", "2147483647+1" })
            Reject(() => Type("W", bad), $"a field: {bad} in W is refused");
        string id = session.Layer("mute")!.Data.Id("controlId").ToString();
        Reject(() => Type("controlId", "8100+1"), "a field: a Control ID is not reckoned");
        Check(session.Layer("mute")!.Data.Id("controlId").ToString() == id && !session.CanUndo, "a field: nothing refused is written");
        Type("name", "1+1");
        Check(session.Layer("mute")!.Name == "1+1", "a field: a name stays as typed");

        session = new(home);
        session.SelectMany(["mute", "volume"]);
        card = new(session);
        Type("H", "30*3");
        Check(session.SelectedLayers.All(layer => layer.Height == 90) && session.Undo() && !session.CanUndo, "a field: several layers get what comes out, one step of undo");
        Type(InspectorModel.GapX, "60/4");
        Check(session.CanUndo, "a field: the gap is reckoned too");
    }
}
