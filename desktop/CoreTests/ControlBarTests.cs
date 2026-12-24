using System.IO;
using Extron.Studio.Core;
using Extron.Studio.Core.Panels;

// 05-037: what the Control Panel edits and what stands on it, without a window. Input → expected result on Home:
// Card 800 × 320, Title 390 × 56, Mute 172 × 66 at 112, 218, Volume 440 × 40 at 330, 230 on a 1280 × 800 screen.
internal static partial class Program
{
    static void CheckControlBarModel(StudioDocument home)
    {
        string untouched = home.Serialize();
        EditorSession Picked(params string[] keys) { var s = new EditorSession(home); s.SelectMany(keys); return s; }
        bool OneStep(EditorSession s) { string after = s.Document.Serialize(); return s.Undo() && !s.CanUndo && s.Document.Serialize() == untouched && s.Redo() && s.Document.Serialize() == after; }

        // One value for several layers
        var pair = Picked("mute", "volume");
        pair.EditSelection("Y", "300");
        Check(pair.RectOf("mute") == new PixelRect(112, 300, 172, 66) && pair.RectOf("volume") == new PixelRect(330, 300, 440, 40) && OneStep(pair), "several layers: one Y for each, one undo step");
        pair = Picked("mute", "volume");
        pair.EditSelection("W", "200");
        Check(pair.RectOf("mute").Width == 200 && pair.RectOf("volume") == new PixelRect(330, 230, 200, 40) && OneStep(pair), "several layers: one width, their corners stay");
        var texts = Picked("mute", "title");
        texts.EditSelection("font.size", "18");
        Check(new ControlBarModel(texts).Text("font.size") == "18" && OneStep(texts), "several layers of different kinds: one font size");
        foreach (var (keys, field, value, why) in new[]
        {
            (new[] { "mute", "volume" }, "W", "0", "a width of zero"), (["mute", "volume"], "X", "left", "a place that is not a number"),
            (["mute", "volume"], "font.size", "18", "a property one of the layers does not have"), (["mute", "title"], "font.size", "0", "a font size of zero")
        })
        {
            var s = Picked(keys);
            Reject(() => s.EditSelection(field, value), $"several layers: {why}");
            Check(!s.CanUndo && s.Document.Serialize() == untouched, $"several layers: {why} changes none of them");
        }

        // As the first one chosen; by the screen
        var same = Picked("volume", "mute");
        same.MatchSelection(LayerAxis.Horizontal);
        Check(same.RectOf("mute") == new PixelRect(112, 218, 440, 66) && same.RectOf("volume") == new PixelRect(330, 230, 440, 40) && OneStep(same), "same width: as the layer chosen first");
        same = Picked("mute", "volume", "title");
        same.MatchSelection(LayerAxis.Vertical);
        Check(same.SelectedLayers.All(layer => layer.Height == 66) && same.RectOf("title").Width == 390 && OneStep(same), "same height: as the layer chosen first, the widths stay");
        same = Picked("mute");
        same.MatchSelection(LayerAxis.Vertical);
        Check(!same.CanMatch && !same.CanUndo, "same size: nothing to do for one layer");
        Reject(() => home.MatchLayers(["mute", "title"], "volume", LayerAxis.Vertical), "same size as a layer that is not chosen");
        var screen = Picked("mute", "volume");
        screen.AlignSelection(LayerAlign.Right, toScreen: true);
        Check(screen.RectOf("mute") == new PixelRect(622, 218, 172, 66) && screen.RectOf("volume") == new PixelRect(840, 230, 440, 40) && OneStep(screen), "to the screen: the group reaches the edge and keeps its places");
        screen = Picked("mute", "volume");
        screen.AlignSelection(LayerAlign.VerticalCenter, toScreen: true);
        Check(screen.RectOf("mute") == new PixelRect(112, 367, 172, 66) && screen.RectOf("volume") == new PixelRect(330, 379, 440, 40) && OneStep(screen), "to the screen: the group's centre, not each layer's");
        screen = Picked("mute");
        screen.AlignSelection(LayerAlign.Bottom, toScreen: true);
        Check(screen.RectOf("mute") == new PixelRect(112, 734, 172, 66) && OneStep(screen), "to the screen: one layer");

        // 05-057: every gap larger or smaller, 46 px between Mute and Volume at first
        var gaps = Picked("volume", "mute");
        gaps.StepSelectionGaps(LayerAxis.Horizontal, 10);
        gaps.StepSelectionGaps(LayerAxis.Horizontal, 1);
        Check(gaps.RectOf("mute").X == 112 && gaps.RectOf("volume") == new PixelRect(341, 230, 440, 40) && gaps.SelectionGap(LayerAxis.Horizontal) == 57 && OneStep(gaps), "gaps: larger, the first layer stays, clicks in a row are one undo step");
        gaps = Picked("mute", "volume");
        gaps.StepSelectionGaps(LayerAxis.Horizontal, -100);
        Check(gaps.RectOf("volume").X == 284 && !gaps.CanStepGaps(LayerAxis.Horizontal, -1) && gaps.CanStepGaps(LayerAxis.Horizontal, 1) && OneStep(gaps), "gaps: smaller stops where the layers touch");
        gaps = Picked("mute", "volume");
        gaps.StepSelectionGaps(LayerAxis.Vertical, -1);
        Check(!gaps.CanUndo && !gaps.CanStepGaps(LayerAxis.Vertical, -1) && !Picked("mute").CanStepGaps(LayerAxis.Horizontal, 1), "gaps: overlapping layers come no closer, one layer has no gap");
        gaps = Picked("mute", "volume");
        gaps.RemoveSelectionGaps(LayerAxis.Vertical);
        Check(!gaps.CanUndo, "gaps: nothing to remove between layers of one row, they do not go apart");
        gaps.RemoveSelectionGaps(LayerAxis.Horizontal);
        Check(gaps.RectOf("volume").X == 284 && OneStep(gaps), "gaps: removed, the first layer stays");
        PixelRect At(int x) => new(x, 0, 10, 10);
        Check(LayerGeometry.StepGaps([At(60), At(0), At(15)], LayerAxis.Horizontal, 3).SequenceEqual([At(66), At(0), At(18)]) &&
            LayerGeometry.StepGaps([At(60), At(0), At(15)], LayerAxis.Horizontal, -8).SequenceEqual([At(47), At(0), At(10)]), "gaps: unequal ones change by the same number, a small one stops at 0");

        // What suits the selection, in the panel's own order
        string Shown(EditorSession s) { var bar = new ControlBarModel(s); return string.Join(" ", ControlBar.Sections(s.Mode).Where(bar.Shows)); }
        Check(Shown(Picked()) == "screen" && Shown(Picked("mute")) == "state text font toscreen geometry id order" &&
            Shown(Picked("title")) == "fill text font toscreen geometry order" && Shown(Picked("card")) == "fill radius toscreen geometry order" &&
            Shown(Picked("volume")) == "fill radius range toscreen geometry id order", "sections: each kind has its own");
        Check(Shown(Picked("mute", "volume")) == "align toscreen gap same geometry order" && Shown(Picked("mute", "title")) == "font align toscreen gap same geometry order", "sections: different kinds share what both have");
        var logic = Picked("mute");
        logic.SetMode(EditorMode.Logic);
        Check(Shown(logic) == "behavior connect ids", "sections: a button in Logic");
        logic.Select("title");
        Check(Shown(logic) == "ids", "sections: a label has no behavior");

        // Shared values and the project's colours
        var several = new ControlBarModel(Picked("mute", "volume"));
        Check(several.Text("X") is null && several.SharedKind is null && new ControlBarModel(Picked("mute")).Text("states.feedback.fill") == "#9E223D" &&
            new ControlBarModel(Picked("volume")).Text("controlId") == "8102", "values: one layer's own, nothing where layers differ");
        Check(string.Join(" ", new ControlBarModel(Picked("volume")).Colors().Select(color => color.Word)) == "LevelKey TrackKey ThumbKey" &&
            string.Join(" ", new ControlBarModel(Picked("title")).Colors().Select(color => color.Path)) == "textColor" && new ControlBarModel(Picked("mute")).Colors().Count == 0, "values: the colours of a kind come from the catalog");
        var colors = several.ProjectColors();
        Check(colors[0] == "#F7FAFF" && colors.Contains("#49A6D8") && colors.Distinct().Count() == colors.Count && several.ProjectColors(2).Count == 2, "values: the project's colours, the most used first");

        // The user's own set
        var saved = new Dictionary<string, List<string>>();
        IReadOnlyList<string> Items(EditorMode mode = EditorMode.Design) => ControlBar.Items(saved, mode, id => id is "Undo" or "ExportCommand");
        Check(Items().SequenceEqual(ControlBar.Sections(EditorMode.Design)) && Items(EditorMode.Logic).SequenceEqual(ControlBar.Sections(EditorMode.Logic)), "set: the usual one until it is changed");
        saved["Design"] = ["align", "command:Undo", "gone", "command:Gone", "behavior", "align", "geometry"];
        Check(string.Join(" ", Items()) == "align command:Undo geometry" && Items(EditorMode.Logic).Count == 3, "set: unknown and repeated items are passed over, Logic keeps its own");
        saved["Design"] = [];
        Check(Items().Count == 0, "set: an empty panel stays empty");
        string Placed(string item, int index) => string.Join("", ControlBar.Place(["a", "b", "c"], item, index));
        Check(Placed("x", 0) == "xabc" && Placed("x", 1) == "axbc" && Placed("x", 9) == "abcx" && Placed("a", 3) == "bca" && Placed("c", 0) == "cab" &&
            Placed("b", 1) == "abc" && Placed("b", 2) == "abc" && Placed("a", 2) == "bac", "set: an item goes before the one it is let go at");
        Check(string.Join("", ControlBar.Without(["a", "b", "c"], "b")) == "ac", "set: an item is taken off");

        // Not enough room
        string Fit(double room) => string.Concat(ControlBar.Fit([100, 100, 100], [5, 1, 5], room, 20).Select(stays => stays ? "+" : "-"));
        Check(Fit(300) == "+++" && Fit(299) == "+-+" && Fit(220) == "+-+" && Fit(219) == "+--" && Fit(10) == "---", "room: the least needed leaves first, the button takes its place too");
        string Mixed(double room) => string.Concat(ControlBar.Fit([100, 50, 300, 60], [9, 1, 5, 2], room, 20).Select(stays => stays ? "+" : "-"));
        Check(Mixed(400) == "++-+" && Mixed(230) == "++-+" && Mixed(229) == "+--+" && Mixed(170) == "++--" && Mixed(500) == "+-++", "room: a wide one gone, the smaller ones that fit come back");
        Check(home.Serialize() == untouched, "the panel's edits leave the source document alone");
    }

    // 05-046: the set of the vertical toolbar and the sections of the properties panel
    static void CheckPanelSets()
    {
        static string Tools(params string[]? saved) => string.Join(" ", Toolbar.Items(saved));
        Check(Tools(null) == "GroupAlignX GroupAlignY GroupSpace GroupOrder" && Tools() == "", "toolbar set: the usual one, or empty when the user emptied it");
        Check(Tools("GroupOrder", "command:FromTheFuture", "command:AlignLeft", "GroupOrder", "fill", null!) == "GroupOrder command:AlignLeft", "toolbar set: unknown and repeated names are passed over");
        Check(Tools("command:SaveProject", "command:Undo", "command:AddButton", "command:ZoomIn") == "", "toolbar set: a menu command that is not a tool does not stand there");

        static string Said(IEnumerable<string> sections) => string.Join(" ", sections);
        string usual = Said(PanelSections.All);
        Check(Said(PanelSections.Shown([], [])) == usual && PanelSections.Saved(PanelSections.All) is { Order.Count: 0, Hidden.Count: 0 }, "panel sections: untouched they are the usual ones and nothing is written down");
        var (order, hidden) = PanelSections.Saved(ControlBar.Without(PanelSections.All, "Text"));
        Check(order.Count == 0 && Said(hidden) == "Text" && !Said(PanelSections.Shown(order, hidden)).Contains("Text"), "panel sections: one taken off is written down by name");
        (order, hidden) = PanelSections.Saved(ControlBar.Place(ControlBar.Without(PanelSections.All, "Text"), "Ids", 0));
        Check(Said(PanelSections.Shown(order, hidden)) == "Ids Position Layout Spacing Background Panel Project Appearance States Fill Stroke Behavior", "panel sections: moved and taken off");
        order.Remove("Stroke");  // as if this version had just brought it
        Check(Said(PanelSections.Shown(order, hidden)).EndsWith("Fill Stroke Behavior", StringComparison.Ordinal), "panel sections: a new one shows up beside the one it usually follows");
        Check(Said(PanelSections.Shown(["Behavior", "Gone", "Ids", "Ids"], [])).StartsWith("Ids ", StringComparison.Ordinal) == false && PanelSections.Shown(["Behavior", "Gone", "Ids"], []) is [.., "Behavior"] all && all.Count == PanelSections.All.Count,
            "panel sections: unknown names are passed over, the behaviour stays last");
        (order, hidden) = PanelSections.Saved([]);
        Check(PanelSections.Shown(order, hidden).Count == 0, "panel sections: all may go");
        Check(Said(PanelSections.Arrange(["Position", "Text", "Ids", "New"], ["Ids", "Position"], section => section)) == "Ids Position New", "panel sections: a selection's stand in that order, one without a place is not lost");
    }
}
