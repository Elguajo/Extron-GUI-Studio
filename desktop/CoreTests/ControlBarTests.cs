using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;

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
        // Clicks join by the time between them, so the clock is the test's own (05-097)
        var clock = new ManualClock();
        var gaps = new EditorSession(home, clock);
        gaps.SelectMany(["volume", "mute"]);
        gaps.StepSelectionGaps(LayerAxis.Horizontal, 10);
        clock.Milliseconds += 1499;
        gaps.StepSelectionGaps(LayerAxis.Horizontal, 1);
        Check(gaps.RectOf("mute").X == 112 && gaps.RectOf("volume") == new PixelRect(341, 230, 440, 40) && gaps.SelectionGap(LayerAxis.Horizontal) == 57 && OneStep(gaps), "gaps: larger, the first layer stays, clicks in a row are one undo step");
        gaps.StepSelectionGaps(LayerAxis.Horizontal, 1);
        clock.Milliseconds += 1500;
        gaps.StepSelectionGaps(LayerAxis.Horizontal, 1);
        Check(gaps.SelectionGap(LayerAxis.Horizontal) == 59 && gaps.Undo() && gaps.SelectionGap(LayerAxis.Horizontal) == 58 && gaps.Undo() && gaps.SelectionGap(LayerAxis.Horizontal) == 57, "gaps: a click 1.5 s later is a step of its own");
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

        // 05-058: the tools of the vertical toolbar. The whole size of the first one chosen
        same = Picked("mute", "volume");
        same.MatchSelection(null);
        Check(same.RectOf("volume") == new PixelRect(330, 230, 172, 66) && same.RectOf("mute") == new PixelRect(112, 218, 172, 66) && OneStep(same), "same size: width and height of the layer chosen first");

        // A row, a column and a grid
        var tidy = Picked("mute", "volume");
        tidy.TidySelection(TidyShape.Row);
        Check(tidy.RectOf("mute") == new PixelRect(112, 218, 172, 66) && tidy.RectOf("volume") == new PixelRect(330, 218, 440, 40) && OneStep(tidy), "tidy: a row keeps its gap and stands by the tops");
        tidy = Picked("mute", "volume");
        tidy.TidySelection(TidyShape.Column);
        Check(tidy.RectOf("mute") == new PixelRect(112, 218, 172, 66) && tidy.RectOf("volume") == new PixelRect(112, 330, 440, 40) && OneStep(tidy), "tidy: a row turned into a column takes its gap along");
        Check(!Picked("mute").CanTidy(TidyShape.Row) && !Picked().CanTidy(TidyShape.Grid) && !Picked("card", "volume", "title").CanTidy(TidyShape.Row), "tidy: one layer has no order, 1630 px of layers do not make a row on a screen of 1280");
        string Tidied(TidyShape shape, params (int X, int Y, int W, int H)[] at) => LayerGeometry.Tidy([.. at.Select(r => new PixelRect(r.X, r.Y, r.W, r.H))], shape, 1280, 800) is { } put
            ? string.Join(" ", put.Select(r => $"{r.X},{r.Y}")) : "no room";
        Check(Tidied(TidyShape.Grid, (100, 100, 80, 40), (205, 96, 80, 40), (310, 103, 80, 40), (98, 170, 80, 40), (214, 166, 80, 40)) == "98,96 199,96 300,96 98,159 199,159", "tidy: two crooked lines of 3 and 2 become an even grid");
        Check(Tidied(TidyShape.Grid, (0, 0, 50, 50), (60, 0, 50, 50), (120, 0, 50, 50), (180, 0, 50, 50)) == "0,0 60,0 0,60 60,60", "tidy: a row of four becomes two by two");
        Check(Tidied(TidyShape.Row, (400, 300, 50, 50), (0, 0, 50, 50), (200, 100, 50, 50)) == "300,0 0,0 150,0", "tidy: scattered ones are read line by line, with no gap across they take the one down");
        Check(Tidied(TidyShape.Row, (0, 0, 50, 50), (10, 10, 50, 50)) == "0,0 66,0", "tidy: a pile has no gap to keep, 16 px");
        Check(Tidied(TidyShape.Row, (1000, 0, 100, 50), (1150, 0, 100, 50), (1100, 90, 100, 50)) == "880,0 1030,0 1180,0", "tidy: what would leave the screen moves back into it");
        Check(Tidied(TidyShape.Row, (0, 0, 400, 50), (500, 0, 400, 50), (0, 100, 400, 50)) == "0,0 440,0 880,0" && Tidied(TidyShape.Row, (0, 0, 700, 50), (0, 90, 700, 50)) == "no room", "tidy: with little room the gaps give way, the sizes do not");
        var uneven = new[] { (0, 0, 50, 20), (80, 0, 90, 40), (0, 70, 70, 30), (100, 70, 40, 30), (0, 130, 60, 60) };
        foreach (var shape in Enum.GetValues<TidyShape>())
        {
            var once = LayerGeometry.Tidy([.. uneven.Select(r => new PixelRect(r.Item1, r.Item2, r.Item3, r.Item4))], shape, 1280, 800)!;
            Check(LayerGeometry.Tidy(once, shape, 1280, 800)!.SequenceEqual(once), $"tidy: a second time changes nothing, {shape}");
        }

        // The look goes to others, the words, the place and the IDs stay
        var painted = Picked("mute");
        painted.EditSelection("states.normal.fill", "#112233");
        painted.EditSelection("font.size", "31");
        string twin = painted.Document.DuplicateLayer("mute").Key;
        var look = painted.SelectionLook!;
        Check(look.Kind == "button" && !look.Fields.ToJsonString().Contains("Mute", StringComparison.Ordinal), "look: taken without the words");
        var fresh = Picked("mute");
        Check(fresh.CanTake(look), "look: goes to another project");
        fresh.GiveLook(look);
        var got = fresh.Layer("mute")!.Data;
        Check(got["states"]!["normal"]!["fill"]!.GetValue<string>() == "#112233" && got["font"]!["size"]!.GetValue<int>() == 31 && got["states"]!["normal"]!["text"]!.GetValue<string>() == "Mute" &&
            got["controlId"]!.GetValue<int>() == 8101 && fresh.RectOf("mute") == new PixelRect(112, 218, 172, 66) && OneStep(fresh), "look: colours and font arrive, text, ID and place stay, one undo step");
        fresh = Picked("title", "card", "volume");
        string slider = fresh.Layer("volume")!.Data.ToJsonString(), shapeOf = fresh.Layer("card")!.Data.ToJsonString();
        fresh.GiveLook(look);
        Check(fresh.Layer("title")!.Data["font"]!["size"]!.GetValue<int>() == 31 && fresh.Layer("title")!.Data["textColor"]!.GetValue<string>() == new EditorSession(home).Layer("title")!.Data["textColor"]!.GetValue<string>() &&
            fresh.Layer("volume")!.Data.ToJsonString() == slider && fresh.Layer("card")!.Data.ToJsonString() == shapeOf && OneStep(fresh), "look: a label takes a button's font alone, a shape and a slider nothing");
        Check(!Picked("card", "volume").CanTake(look) && !Picked().CanTake(look) && !Picked("mute").CanTake(null) && Picked("mute", "volume").SelectionLook is null, "look: needs one layer to take from and one that fits to give to");
        fresh = Picked("mute");
        fresh.GiveLook(fresh.SelectionLook!);
        Check(!fresh.CanUndo && twin != "mute", "look: its own changes nothing");
        look = Picked("volume").SelectionLook!;
        fresh = Picked("volume");
        fresh.EditSelection("max", "50");
        fresh.EditSelection("native.trackColor", "#000000");
        fresh.GiveLook(look);
        Check(fresh.Layer("volume")!.Data["max"]!.GetValue<int>() == 50 && fresh.Layer("volume")!.Data["native"]!["trackColor"]!.GetValue<string>() == "#455872", "look: a slider's colours, not its range");

        // What suits the selection, in the panel's own order
        string Shown(EditorSession s) { var bar = new ControlBarModel(s); return string.Join(" ", ControlBar.Usual(s.Mode).Where(bar.Shows)); }
        Check(Shown(Picked()) == "kinds" && Shown(Picked("mute")) == "similar font toscreen order" &&
            Shown(Picked("title")) == "similar fill text font toscreen order" && Shown(Picked("card")) == "similar fill radius toscreen order" &&
            Shown(Picked("volume")) == "similar fill radius range toscreen order", "sections: each kind has its own");
        Check(ControlBar.Sections(EditorMode.Design).Except(ControlBar.Usual(EditorMode.Design)).SequenceEqual(["geometry"]) && new ControlBarModel(Picked("mute")) is var own && own.Shows("geometry") && !ControlBar.Sections(EditorMode.Design).Contains("id"),
            "sections: geometry remains optional, vendor IDs are absent");
        Check(Shown(Picked("mute", "volume")) == "similar align toscreen gap same order" && Shown(Picked("mute", "title")) == "similar font align toscreen gap same order", "sections: different kinds share what both have");
        var logic = Picked("mute");
        logic.SetMode(EditorMode.Logic);
        Check(Shown(logic) == "behavior connect", "sections: a button in Logic");
        logic.Select("title");
        Check(Shown(logic) == "", "sections: a label has no behavior");

        // 05-063: nothing selected, the layers of the screen by kind; one step selects all of a kind
        string Kinds(EditorSession s) { var bar = new ControlBarModel(s); return $"{bar.LayerCount}: " + string.Join(" ", bar.Kinds.Select(kind => $"{kind.Kind.Key} {kind.Count}")); }
        var byKind = Picked();
        Check(Kinds(byKind) == "4: button 1 label 1 shape 1 slider 1", "kinds: what stands on the screen, in the catalog's order: " + Kinds(byKind));
        string second = byKind.AddLayer("button", new PixelRect(600, 500, 100, 40));
        byKind.Select(null);
        byKind.SelectAll("button");
        Check(Kinds(byKind).StartsWith("5: button 2 ", StringComparison.Ordinal) && byKind.Selected.SequenceEqual(["mute", second]) && Shown(byKind).StartsWith("similar font ", StringComparison.Ordinal), "kinds: all buttons and nothing else");
        byKind.EditSelection("states.normal.fill", "#112233");
        Check(byKind.SelectedLayers.All(layer => layer.Data["states"]!["normal"]!["fill"]!.GetValue<string>() == "#112233") && byKind.Undo() && byKind.Undo() && byKind.Document.Serialize() == untouched, "kinds: one colour for all buttons, one undo step");
        byKind.Select("title");
        byKind.SelectAll("gauge");
        Check(byKind.Selected.SequenceEqual(["title"]), "kinds: none of a kind, the selection stays");
        byKind.AddScreen(false);
        Check(Kinds(byKind) == "0: " && Shown(byKind) == "kinds", "kinds: an empty screen has none");
        byKind.SelectAll("button");
        Check(byKind.Selected.Count == 0, "kinds: only of the active screen");

        // 05-068: from one layer to all of its screen that look like it; words, place, size, IDs and range may differ
        var alike = Picked("mute");
        Check(alike.Similar.SequenceEqual(["mute"]) && !new ControlBarModel(alike).MoreSimilar, "similar: the only button has none");
        alike.SelectSimilar();
        Check(alike.Selected.SequenceEqual(["mute"]) && Picked().Similar.Count == 0, "similar: none, the selection stays; nothing selected, nothing to look like");
        alike.DuplicateSelection();
        string near = alike.Selection!;
        alike.EditSelection("states.normal.text", "Another");
        alike.EditSelection("X", "700");
        alike.EditSelection("W", "90");
        alike.Select("mute");
        alike.DuplicateSelection();
        string far = alike.Selection!;
        alike.EditSelection("states.pressed.fill", "#112233");
        alike.Select("mute");
        Check(alike.Similar.SequenceEqual(["mute", near]) && new ControlBarModel(alike) is { SimilarCount: 2, MoreSimilar: true }, "similar: another text, place, size and ID is the same look, another colour of one state is not");
        string beforeSimilar = alike.Document.Serialize();
        alike.SelectSimilar();
        Check(alike.Selected.Count == 2 && alike.Selection == "mute" && alike.IsSelected(near) && !new ControlBarModel(alike).MoreSimilar && alike.Document.Serialize() == beforeSimilar, "similar: selected together, the layer it began with stays main, the document is as it was");
        alike.EditSelection("font.size", "17");
        Check(alike.Layer("mute")!.Data["font"]!["size"]!.GetValue<int>() == 17 && alike.Layer(near)!.Data["font"]!["size"]!.GetValue<int>() == 17 && alike.Layer(far)!.Data["font"]!["size"]!.GetValue<int>() == 24, "similar: edited together, the other button is left alone");
        alike.Undo();
        alike.SelectMany(["mute", far]);
        alike.SelectSimilar();
        Check(alike.Selected.Count == 3 && alike.Selection == far, "similar: two looks selected, what is like either joins");
        alike.Select("volume");
        alike.DuplicateSelection();
        alike.EditSelection("max", "50");
        Check(alike.Similar.Count == 2, "similar: a slider with another range looks the same");
        alike.SetMode(EditorMode.Logic);
        Check(alike.Similar.Count == 0, "similar: a tool of Design");
        var small = alike.Layer("title")!.Data.DeepClone().AsObject();
        small["textColor"] = small["textColor"]!.GetValue<string>().ToLowerInvariant();
        Check(StudioDocument.LookAlike(alike.Layer("title")!.Data, small) && !StudioDocument.LookAlike(alike.Layer("title")!.Data, alike.Layer("mute")!.Data), "similar: a colour in small letters is the same, another kind is not");
        small.Remove("textAlign");
        Check(!StudioDocument.LookAlike(alike.Layer("title")!.Data, small) && !StudioDocument.LookAlike(small, alike.Layer("title")!.Data), "similar: a property only one of them has is a difference, asked either way");
        alike = Picked("title");
        alike.AddScreen(false);
        string elsewhere = alike.ActiveScreen;
        alike.Select("mute");
        Check(alike.ActiveScreen != elsewhere && alike.Similar.SequenceEqual(["mute"]), "similar: of the layer's own screen");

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
        Check(Items().SequenceEqual(ControlBar.Usual(EditorMode.Design)) && Items(EditorMode.Logic).SequenceEqual(ControlBar.Usual(EditorMode.Logic)), "set: the usual one until it is changed");
        saved["Design"] = ["align", "command:Undo", "gone", "command:Gone", "behavior", "align", "geometry"];
        Check(string.Join(" ", Items()) == "align command:Undo geometry" && Items(EditorMode.Logic).SequenceEqual(["behavior", "connect", "map"]), "set: unknown and repeated items are passed over, Logic keeps its own");
        saved["Design"] = ["command:Undo", "screen", "align"];
        Check(string.Join(" ", Items()) == "command:Undo kinds align", "set: where the screen's background stood, the kinds stand");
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
        Check(Tools(null) == "GroupSize GroupTidy command:CopyLook command:PasteLook GroupOrder" && Tools() == "", "toolbar set: the usual one, or empty when the user emptied it");
        Check(Toolbar.Usual.All(Toolbar.All.Contains) && Tools("GroupAlignX", "GroupSpace") == "GroupAlignX GroupSpace", "toolbar set: aligning left the usual set, not the list");
        Check(Tools("GroupOrder", "command:FromTheFuture", "command:AlignLeft", "GroupOrder", "fill", null!) == "GroupOrder command:AlignLeft", "toolbar set: unknown and repeated names are passed over");
        Check(Tools("command:SaveProject", "command:Undo", "command:AddButton", "command:ZoomIn") == "", "toolbar set: a menu command that is not a tool does not stand there");

        static string Said(IEnumerable<string> sections) => string.Join(" ", sections);
        string usual = Said(PanelSections.Usual);
        Check(Said(PanelSections.Shown([], [])) == usual && PanelSections.Saved(PanelSections.Usual) is { Order.Count: 0, Hidden.Count: 0 }, "panel sections: untouched they are the usual ones and nothing is written down");
        var (order, hidden) = PanelSections.Saved(ControlBar.Without(PanelSections.Usual, "Text"));
        Check(order.Count == 0 && Said(hidden) == "Text" && !Said(PanelSections.Shown(order, hidden)).Contains("Text"), "panel sections: one taken off is written down by name");
        (order, hidden) = PanelSections.Saved(ControlBar.Place(ControlBar.Without(PanelSections.Usual, "Text"), "Stroke", 0));
        Check(Said(PanelSections.Shown(order, hidden)) == "Stroke Position Layout Spacing Background Panel Project Appearance States Fill Behavior", "panel sections: moved and taken off");
        order.Remove("Stroke");  // as if this version had just brought it
        Check(Said(PanelSections.Shown(order, hidden)).EndsWith("Fill Stroke Behavior", StringComparison.Ordinal), "panel sections: a new one shows up beside the one it usually follows");
        Check(Said(PanelSections.Shown(["Behavior", "Gone", "Ids", "Ids"], [])).StartsWith("Ids ", StringComparison.Ordinal) == false && PanelSections.Shown(["Behavior", "Gone", "Ids"], []) is [.., "Behavior"] all && all.Count == PanelSections.Usual.Count,
            "panel sections: unknown names are passed over, the behaviour stays last");
        // 05-079: the Object ID is there only for those who asked for it
        Check(!usual.Contains("ObjectId", StringComparison.Ordinal) && !Said(PanelSections.Shown(order, hidden)).Contains("ObjectId", StringComparison.Ordinal), "panel sections: the Object ID is not among the usual ones, nor in an order written down before it came");
        (order, hidden) = PanelSections.Saved(PanelSections.All);
        Check(Said(PanelSections.Shown(order, hidden)) == Said(PanelSections.All) && hidden.Count == 0, "panel sections: only generic sections remain");
        (order, hidden) = PanelSections.Saved(ControlBar.Without(PanelSections.Shown(order, hidden), "ObjectId"));
        Check(order.Count == 0 && hidden.Count == 0, "panel sections: taken off again, nothing is written down");
        (order, hidden) = PanelSections.Saved([]);
        Check(PanelSections.Shown(order, hidden).Count == 0, "panel sections: all may go");
        Check(Said(PanelSections.Arrange(["Position", "Text", "Ids", "New"], ["Ids", "Position"], section => section)) == "Ids Position New", "panel sections: a selection's stand in that order, one without a place is not lost");
    }
}
