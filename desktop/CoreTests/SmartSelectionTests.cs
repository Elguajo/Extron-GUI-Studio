using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Agent;

// 05-106: an even row, column or grid. Input → expected result as in docs/history/05-106-smart-selection.md.
internal static partial class Program
{
    // Buttons on the first page of Audio, away from its own layers; their keys in the order given
    static (StudioDocument Document, List<string> Keys) Buttons(params PixelRect[] rects)
    {
        var document = StudioDocument.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json")));
        var keys = new List<string>();
        foreach (var rect in rects)
        {
            var added = document.AddLayer("home", "button", rect);
            document = added.Document;
            keys.Add(added.Key);
        }
        return (document, keys);
    }

    static PixelRect[] ButtonRow(int count, int gap) => [.. Enumerable.Range(0, count).Select(i => new PixelRect(40 + i * (100 + gap), 600, 100, 50))];

    static void CheckSmartSelection()
    {
        CheckSmartLayout();
        CheckSmartEdits();
        CheckSmartGrid();
        CheckSmartSizes();
        CheckSmartGroups();
        CheckSmartAgent();
    }

    static void CheckSmartLayout()
    {
        static string Xs(IEnumerable<PixelRect> rects) => string.Join(" ", rects.Select(rect => rect.X));
        static string At(IEnumerable<PixelRect> rects) => string.Join(" ", rects.Select(rect => $"{rect.X},{rect.Y}"));
        PixelRect[] row = [new(240, 10, 80, 40), new(0, 0, 100, 60), new(120, 5, 100, 50)];
        var line = SmartLayout.Of(row)!;
        Check(line.Axis == LayerAxis.Horizontal && line.Order.SequenceEqual([1, 2, 0]) && line.Columns == 3 && line.GapAfter(0, LayerAxis.Horizontal) == 20 &&
            line.GapAfter(2, LayerAxis.Horizontal) is null && line.GapAfter(0, LayerAxis.Vertical) is null, "smart row: read by place, whatever the order and sizes");
        Check(At(line.Lay(line.Order)) == "0,0 120,5 240,10" && At(line.Lay(line.Moved([0], 0))) == "0,10 100,0 220,5", "smart row: moved to the front, each keeps its height on the panel and the gaps stay");
        Check(line.Moved([1], 3).SequenceEqual([2, 0, 1]) && line.Moved([1], 0).SequenceEqual(line.Order) && line.Moved([1], 1).SequenceEqual(line.Order) &&
            line.Moved([1, 0], 1).SequenceEqual([1, 0, 2]) && line.Swapped(1, 0).SequenceEqual([0, 2, 1]), "smart row: insertion, no move, several together, a swap");
        Check(Xs(line.Lay(line.Order, (LayerAxis.Horizontal, 24))) == "0 124 248", "smart row: one gap everywhere, the first stays");
        Check(SmartLayout.Of([new(5, 0, 10, 10), new(0, 40, 30, 10), new(0, 20, 20, 10)]) is { Axis: LayerAxis.Vertical, Columns: 1 } column && column.Order.SequenceEqual([0, 2, 1]) &&
            At(column.Lay(column.Swapped(0, 1))) == "0,0 0,20 5,40", "smart column");
        Check(SmartLayout.Of([new(0, 0, 10, 10), new(20, 0, 10, 10), new(41, 0, 10, 10)]) is not null && SmartLayout.Of([new(0, 0, 10, 10), new(20, 0, 10, 10), new(42, 0, 10, 10)]) is null,
            "smart row: the pixel left by equal gaps is let pass, two are not");
        Check(SmartLayout.Of([new(0, 0, 10, 10)]) is null && SmartLayout.Of([new(0, 0, 100, 100), new(10, 10, 20, 20)]) is null && SmartLayout.Of([new(0, 0, 10, 10), new(20, 30, 10, 10)]) is null &&
            SmartLayout.Of([new(0, 0, 10, 10), new(9, 0, 10, 10)]) is null, "no smart selection: one layer, a background, stairs, an overlap");

        PixelRect[] cells = [.. Enumerable.Range(0, 5).Select(i => new PixelRect(i % 3 * 110, i / 3 * 60, 100, 50))];
        var grid = SmartLayout.Of(cells)!;
        Check(grid.Axis is null && grid.Columns == 3 && grid.GapAfter(1, LayerAxis.Horizontal) == 10 && grid.GapAfter(2, LayerAxis.Horizontal) is null &&
            grid.GapAfter(1, LayerAxis.Vertical) == 10 && grid.GapAfter(2, LayerAxis.Vertical) is null, "smart grid: a shorter last line");
        Check(At(grid.Lay(grid.Order, (LayerAxis.Vertical, 30))) == "0,0 110,0 220,0 0,80 110,80" && At(grid.Lay(grid.Order, (LayerAxis.Horizontal, 0))) == "0,0 100,0 200,0 0,60 100,60",
            "smart grid: the gaps of lines and columns change apart");
        Check(grid.Moved([0], 4).SequenceEqual([1, 2, 3, 0, 4]) && grid.Lay([.. grid.Order.Skip(1)]).Count == 4 && At(grid.Lay([.. grid.Order.Skip(1)])) == "0,0 110,0 220,0 0,60",
            "smart grid: reads on from line to line");
        // Different widths: a column is as wide as its widest, and centred ones stay centred
        PixelRect[] centred = [new(0, 0, 100, 50), new(110, 0, 60, 50), new(20, 60, 60, 50), new(120, 60, 40, 50)];
        Check(SmartLayout.Of(centred) is { Columns: 2 } mixed && At(mixed.Lay(mixed.Order)) == "0,0 110,0 20,60 120,60" && At(mixed.Lay(mixed.Swapped(0, 1))) == "0,0 70,0 0,60 100,60",
            "smart grid: centred columns take the width of what they get");
        Check(SmartLayout.Of([new(0, 0, 100, 50), new(110, 0, 60, 50), new(7, 60, 60, 50), new(120, 60, 40, 50)]) is null, "no smart grid: a column without a common side");
        foreach (var shape in Enum.GetValues<TidyShape>())
            Check(SmartLayout.Of(LayerGeometry.Tidy([new(3, 9, 80, 40), new(140, 12, 120, 40), new(9, 80, 100, 40), new(170, 90, 60, 40)], shape, 1280, 800)!) is not null, $"tidy {shape} gives a smart selection");
    }

    static void CheckSmartEdits()
    {
        var (document, keys) = Buttons(ButtonRow(4, 20));
        string untouched = document.Serialize();
        EditorSession Row() { var s = new EditorSession(document); s.SelectMany(keys); return s; }
        int[] Xs(EditorSession s) => [.. keys.Where(key => s.Layer(key) is not null).Select(key => s.RectOf(key).X)];
        void Edit(string name, Action<EditorSession> act, params int[] xs)
        {
            var s = Row();
            var ids = keys.ToDictionary(key => key, key => (s.Layer(key)!.Data["objectId"]!.ToJsonString(), s.Layer(key)!.Data["controlId"]!.ToJsonString()));
            string order = string.Join(",", s.Screen("home").Layers.Select(layer => layer.Key));
            act(s);
            string after = s.Document.Serialize();
            Check(Xs(s).SequenceEqual(xs) && keys.All(key => ids[key] == (s.Layer(key)!.Data["objectId"]!.ToJsonString(), s.Layer(key)!.Data["controlId"]!.ToJsonString())) &&
                order == string.Join(",", s.Screen("home").Layers.Select(layer => layer.Key)) && s.Smart is not null && s.Selected.Count == 4, name + ": IDs, stacking and selection stay");
            Check(s.Undo() && !s.CanUndo && s.Document.Serialize() == untouched && s.Redo() && s.Document.Serialize() == after, name + ": one undo step");
        }
        Edit("smart gap 20 → 24", s => s.SpaceSmart(LayerAxis.Horizontal, 24), 40, 164, 288, 412);
        Edit("smart gap 0", s => s.SpaceSmart(LayerAxis.Horizontal, 0), 40, 140, 240, 340);
        Edit("smart: A behind C", s => s.MoveSmart([keys[0]], 3), 280, 40, 160, 400);
        Edit("smart: A to the end", s => s.MoveSmart([keys[0]], 4), 400, 40, 160, 280);
        Edit("smart: A and C before B", s => s.MoveSmart([keys[0], keys[2]], 1), 40, 280, 160, 400);
        Edit("smart: A and D swapped", s => s.SwapSmart(keys[0], keys[3]), 400, 160, 280, 40);
        var still = Row();
        still.MoveSmart([keys[1]], 1);
        still.MoveSmart([keys[1]], 2);
        still.SwapSmart(keys[1], keys[1]);
        still.SpaceSmart(LayerAxis.Horizontal, 20);
        Check(!still.CanUndo, "smart: back in its place adds no step");
        Reject(() => still.SpaceSmart(LayerAxis.Horizontal, -1), "smart: a gap below 0");
        Reject(() => still.SpaceSmart(LayerAxis.Vertical, 5), "smart: a row has no gaps down the page");

        // Marks
        var marks = Row();
        marks.Mark([keys[1]]);
        marks.Mark([keys[2]], add: true);
        marks.Mark([keys[1]], add: true);
        Check(marks.Marked.SequenceEqual([keys[2]]) && !marks.CanUndo, "marks: one, with Shift one more and one less, no edit");
        marks.Mark(["title"]);
        Check(marks.Marked.SequenceEqual([keys[2]]) && marks.ClearMarks() && !marks.ClearMarks() && marks.Selected.Count == 4, "marks: only selected layers; cleared they leave the selection");
        marks.Mark([keys[1]]);
        marks.DeleteSelection();
        Check(marks.Layer(keys[1]) is null && Xs(marks).SequenceEqual([40, 160, 280]) && marks.Selected.Count == 3 && marks.Marked.Count == 0, "delete a marked one: the row closes up and stays selected");
        Check(marks.Undo() && !marks.CanUndo && marks.Document.Serialize() == untouched, "delete a marked one: one undo step");
        marks.SelectMany(keys);
        marks.Mark([keys[1]]);
        marks.DuplicateSelection();
        string copy = marks.Marked.Single();
        Check(Xs(marks).SequenceEqual([40, 160, 400, 520]) && marks.RectOf(copy).X == 280 && marks.Selected.Count == 5 &&
            marks.Screens.SelectMany(screen => screen.Layers).Select(layer => layer.Data["objectId"]!.GetValue<int>()).GroupBy(id => id).All(group => group.Count() == 1), "copy a marked one: right after the original, IDs of its own, the rest make room");
        Check(marks.Undo() && !marks.CanUndo && marks.Document.Serialize() == untouched, "copy a marked one: one undo step");
        marks.SelectMany(keys);
        marks.Mark([keys[0], keys[3]]);
        LayerClip? kept = null;
        marks.CutSelection(clip => kept = clip);
        Check(kept!.Count == 2 && Xs(marks).SequenceEqual([40, 160]), "cut takes the marked ones and closes the row");
        marks.Undo();
        marks.SelectMany(keys);
        marks.Mark(keys);
        marks.DeleteSelection();
        Check(keys.All(key => marks.Layer(key) is null) && marks.Selected.Count == 0, "all marked: all go");
        marks.Undo();
        marks.SelectMany(keys);
        marks.Mark([keys[1]]);
        marks.Select(keys[0]);
        Check(marks.Marked.Count == 0, "another selection drops the marks");

        // Where there is none
        marks.SelectMany(keys);
        marks.Mark([keys[1]]);
        marks.SetMode(EditorMode.Logic);
        Check(marks.Smart is null && marks.Marked.Count == 0, "Logic has no smart selection");
        marks.SetMode(EditorMode.Design);
        marks.SetRect(keys[3], marks.RectOf(keys[3]) with { X = 900 });
        Check(marks.Smart is null && marks.Marked.Count == 0, "an uneven row has no marks");
        marks.DuplicateSelection();
        Check(marks.Selected.Count == 4 && !marks.Selected.Intersect(keys).Any(), "and Ctrl+D copies the whole selection there");
        foreach (bool locks in new[] { true, false })
        {
            var s = Row();
            if (locks) s.Lock([keys[1]], true); else s.Hide([keys[1]], true);
            Check(s.Selected.Count == 4 && s.Smart is null, $"no smart selection with a {(locks ? "locked" : "hidden")} layer");
        }
    }

    // A group is one object: it moves whole, alone it is no row
    // The gap fields and buttons of the panels: on a grid they work by columns and lines, not as on one long row
    static void CheckSmartGrid()
    {
        var (document, keys) = Buttons([.. Enumerable.Range(0, 5).Select(i => new PixelRect(40 + i % 3 * 112, 500 + i / 3 * 60, 100, 50))]);
        var s = new EditorSession(document);
        s.SelectMany(keys);
        string At() => string.Join(" ", keys.Select(key => $"{s.RectOf(key).X},{s.RectOf(key).Y}"));
        string untouched = At();
        Check(s.SelectionGap(LayerAxis.Horizontal) == 12 && s.SelectionGap(LayerAxis.Vertical) == 10, "a grid: both gaps are read");
        s.SpaceSelection(LayerAxis.Horizontal, 20);
        Check(At() == "40,500 160,500 280,500 40,560 160,560" && s.SelectionGap(LayerAxis.Vertical) == 10 && s.Undo() && At() == untouched && !s.CanUndo, "a grid: a typed gap keeps it a grid, one undo step");
        s.StepSelectionGaps(LayerAxis.Vertical, 5);
        s.StepSelectionGaps(LayerAxis.Vertical, 1);
        Check(At() == "40,500 152,500 264,500 40,566 152,566" && s.Undo() && At() == untouched, "a grid: larger gaps, clicks in a row are one undo step");
        s.StepSelectionGaps(LayerAxis.Vertical, -50);
        Check(s.SelectionGap(LayerAxis.Vertical) == 0 && !s.CanStepGaps(LayerAxis.Vertical, -1) && s.CanStepGaps(LayerAxis.Horizontal, -1), "a grid: gaps stop at 0");
        s.RemoveSelectionGaps(LayerAxis.Horizontal);
        Check(At() == "40,500 140,500 240,500 40,550 140,550", "a grid: no gaps, still a grid");
        var before = s.Document;
        s.SpaceSelection(LayerAxis.Horizontal);
        Check(ReferenceEquals(s.Document, before), "a grid: equal gaps are there already");
    }

    // A marked one of another size: the rest make room, the gaps stay
    static void CheckSmartSizes()
    {
        static string All(EditorSession s, List<string> keys) => string.Join(" ", keys.Select(key => s.RectOf(key)).Select(r => $"{r.X},{r.Y},{r.Width},{r.Height}"));
        var (document, keys) = Buttons(ButtonRow(4, 20));
        void Row(string name, int[] marks, int held, PixelRect to, string expected)
        {
            var s = new EditorSession(document);
            s.SelectMany(keys);
            s.Mark([.. marks.Select(i => keys[i])]);
            string before = All(s, keys);
            s.ResizeSmart(keys[held], to);
            Check(All(s, keys) == expected && s.Marked.Count == marks.Length && s.Selected.Count == 4 && s.Undo() && !s.CanUndo && All(s, keys) == before, $"{name}: {expected}");
        }
        Row("wider to the right: the first stays", [1], 1, new(160, 600, 130, 50), "40,600,100,50 160,600,130,50 310,600,100,50 430,600,100,50");
        Row("wider to the left: the last stays", [1], 1, new(130, 600, 130, 50), "10,600,100,50 130,600,130,50 280,600,100,50 400,600,100,50");
        Row("from the middle: both sides make room", [1], 1, new(145, 600, 130, 50), "25,600,100,50 145,600,130,50 295,600,100,50 415,600,100,50");
        Row("narrower: the row closes up", [0], 0, new(40, 600, 60, 50), "40,600,60,50 120,600,100,50 240,600,100,50 360,600,100,50");
        Row("higher: nobody has to move", [2], 2, new(280, 580, 100, 70), "40,600,100,50 160,600,100,50 280,580,100,70 400,600,100,50");
        Row("two marked change alike, the row begins where it did", [1, 2], 2, new(280, 600, 120, 60), "40,600,100,50 160,600,120,60 300,600,120,60 440,600,100,50");
        Row("two marked to the left: the row ends where it did", [1, 2], 1, new(140, 600, 120, 50), "0,600,100,50 120,600,120,50 260,600,120,50 400,600,100,50");
        var only = new EditorSession(document);
        only.SelectMany(keys);
        only.ResizeSmart(keys[0], only.RectOf(keys[0]));
        Reject(() => only.ResizeSmart(keys[0], new(40, 600, 0, 50)), "a width of 0");
        string[] pair = [keys[1], keys[2]];
        Check(!only.CanUndo && only.Smart is { } even && even.Share(pair, keys[2], LayerAxis.Horizontal, true) == .5 && even.Share(pair, keys[1], LayerAxis.Horizontal, true) == 1 &&
            even.Share(pair, keys[1], LayerAxis.Horizontal, false) == .5 && even.Share(pair, keys[2], LayerAxis.Vertical, true) == 1, "the same size is no step; two growing toward the mouse share its way");

        // Sizes that differ: as many times larger, each on its own height
        var (mixed, three) = Buttons(new(40, 600, 100, 50), new(160, 610, 50, 30), new(230, 600, 80, 50));
        var m = new EditorSession(mixed);
        m.SelectMany(three);
        m.Mark(three);
        m.ResizeSmart(three[0], new(40, 600, 200, 100));
        Check(All(m, three) == "40,600,200,100 260,610,100,60 380,600,160,100", "different sizes: all twice as large");

        // A column and a grid
        var (stack, items) = Buttons(new(40, 400, 100, 50), new(40, 460, 100, 50), new(40, 520, 100, 50));
        var c = new EditorSession(stack);
        c.SelectMany(items);
        c.ResizeSmart(items[1], new(40, 460, 120, 80));
        Check(All(c, items) == "40,400,100,50 40,460,120,80 40,550,100,50", "a column makes room downward");
        var (table, cells) = Buttons([.. Enumerable.Range(0, 5).Select(i => new PixelRect(40 + i % 3 * 120, 500 + i / 3 * 60, 100, 50))]);
        var g = new EditorSession(table);
        g.SelectMany(cells);
        g.Mark([cells[1]]);
        g.ResizeSmart(cells[1], new(160, 500, 130, 70));
        Check(All(g, cells) == "40,500,100,50 160,500,130,70 310,500,100,50 40,580,100,50 160,580,100,50" && g.Smart is { Layout.Axis: null } && g.Marked.Count == 1, "a grid: the column and the line make room, it is still a grid");
        Check(g.Undo(), "a grid: one undo step");
        g.ResizeSmart(cells[1], new(130, 500, 130, 50));
        Check(All(g, cells) == "10,500,100,50 130,500,130,50 280,500,100,50 10,560,100,50 130,560,100,50", "a grid to the left: the columns behind stay");

        // A group is stretched whole, IDs stay
        var (loose, parts) = Buttons([.. ButtonRow(3, 20), new(290, 610, 20, 20)]);
        var grouped = new EditorSession(loose.GroupLayers([parts[2], parts[3]]));
        grouped.SelectMany(parts);
        List<string?> Ids() => [.. parts.Select(key => grouped.Layer(key)!.Data["objectId"]?.ToJsonString())];
        var ids = Ids();
        grouped.Mark([parts[2], parts[3]]);
        grouped.ResizeSmart(parts[2], new(280, 600, 200, 100));
        Check(All(grouped, parts) == "40,600,100,50 160,600,100,50 280,600,200,100 300,620,40,40" && Ids().SequenceEqual(ids), "a group is stretched with what is in it");
    }

    static void CheckSmartGroups()
    {
        var (document, keys) = Buttons([.. ButtonRow(3, 20), new(290, 610, 20, 20)]);
        document = document.GroupLayers([keys[2], keys[3]]);
        var s = new EditorSession(document);
        s.SelectMany([keys[2], keys[3]]);
        Check(s.Smart is null, "one group is no smart selection");
        s.SelectMany(keys);
        Check(s.Smart is { Count: 3 } row && row.KeysAt(2).ToHashSet().SetEquals([keys[2], keys[3]]), "a group among others is one of them");
        s.MoveSmart([keys[2]], 0);
        Check(s.RectOf(keys[2]).X == 40 && s.RectOf(keys[3]) == new PixelRect(50, 610, 20, 20) && s.RectOf(keys[0]).X == 160, "a group moves whole");
        s.Mark(s.Smart!.KeysAt(0));
        s.DuplicateSelection();
        Check(s.Smart is { Count: 4 } && s.Marked.Count == 2 && s.Layer(s.Marked[0])!.Group is { } made && made != s.Layer(keys[2])!.Group && s.RectOf(keys[0]).X == 280, "its copy is a group of its own");
    }

    static void CheckSmartAgent()
    {
        var (document, keys) = Buttons(ButtonRow(4, 20));
        string list = JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(keys))!.ToJsonString();
        void Same(string name, Action<EditorSession> act, string op)
        {
            var s = new EditorSession(document);
            s.SelectMany(keys);
            act(s);
            var (made, _) = StudioCommands.ApplyAll(document, JsonNode.Parse($"[{op}]")!.AsArray());
            Check(s.CanUndo && made.Serialize() == s.Document.Serialize(), $"{name}: the editor and an agent get the same document");
        }
        Same("smart gap", s => s.SpaceSmart(LayerAxis.Horizontal, 7), $$"""{"op":"spaceEvenly","layers":{{list}},"axis":"horizontal","gap":7}""");
        Same("smart move", s => s.MoveSmart([keys[0]], 3), $$"""{"op":"moveInLayout","layers":{{list}},"moved":["{{keys[0]}}"],"target":"{{keys[2]}}","after":true}""");
        Same("smart swap", s => s.SwapSmart(keys[0], keys[3]), $$"""{"op":"swapInLayout","layers":{{list}},"layer":"{{keys[0]}}","target":"{{keys[3]}}"}""");
        Same("smart size", s => { s.Mark([keys[1], keys[2]]); s.ResizeSmart(keys[2], new(280, 600, 120, 60)); }, $$"""{"op":"resizeInLayout","layers":{{list}},"resized":["{{keys[1]}}","{{keys[2]}}"],"layer":"{{keys[2]}}","x":280,"y":600,"width":120,"height":60}""");
        Same("smart copy", s => { s.Mark([keys[1]]); s.DuplicateSelection(); }, $$"""{"op":"duplicateInLayout","layers":{{list}},"copied":["{{keys[1]}}"]}""");
        Same("smart delete", s => { s.Mark([keys[1]]); s.DeleteSelection(); }, $$"""{"op":"deleteFromLayout","layers":{{list}},"deleted":["{{keys[1]}}"]}""");
        string before = document.Serialize();
        foreach (string bad in new[]
        {
            $$"""{"op":"moveInLayout","layers":{{list}},"moved":["open-audio"],"target":"{{keys[2]}}","after":true}""",
            $$"""{"op":"swapInLayout","layers":["{{keys[0]}}","{{keys[1]}}"],"layer":"{{keys[0]}}","target":"{{keys[3]}}"}""",
            $$"""{"op":"spaceEvenly","layers":["{{keys[0]}}","{{keys[1]}}","{{keys[3]}}"],"axis":"horizontal","gap":7}""",
            $$"""{"op":"resizeInLayout","layers":{{list}},"resized":["open-audio"],"layer":"{{keys[2]}}","x":280,"y":600,"width":120,"height":60}""",
            $$"""{"op":"deleteFromLayout","layers":["{{keys[0]}}"],"deleted":["{{keys[0]}}"]}"""
        }) Reject(() => StudioCommands.ApplyAll(document, JsonNode.Parse($"[{bad}]")!.AsArray()), "smart, refused");
        Check(document.Serialize() == before, "smart: a refused operation changes nothing");
    }
}
