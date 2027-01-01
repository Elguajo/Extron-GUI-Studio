using Editor.Core.Editing;
using Editor.Core.Model;

// 05-136: the layer whose size the others take, and the key object that stays while the others are arranged by it.
// Home: Title (112, 108, 390 × 56), Mute (112, 218, 172 × 66), Volume (330, 230, 440 × 40).
internal static partial class Program
{
    static void CheckKeyObject(Document home)
    {
        // The one chosen first, whatever is held or moved afterwards
        var s = new EditorSession(home);
        s.Select("mute");
        s.ToggleSelection("volume");
        s.ToggleSelection("title");
        s.SelectMany(s.Selected, "mute");  // what a press on Mute does before a drag
        s.MatchSelection(LayerAxis.Vertical);
        Check(s.RectOf("volume").Height == 66 && s.RectOf("title").Height == 66 && s.RectOf("mute").Height == 66, "same size: Mute was chosen first and still gives the size after the group is held by it");
        s.ToggleSelection("mute");
        Check(s.SizeSample == "volume", "same size: with the first one taken out the next one chosen gives the size");
        s.Select(null);
        s.SelectTogether(["volume", "mute"]);
        Check(s.SizeSample == "mute" && s.Selection == "mute" && s.Selected.Count == 2, "same size: of layers taken by a frame the top left one gives the size");
        s.Select("volume");
        s.SelectTogether(["card", "title", "mute", "volume"]);
        Check(s.SizeSample == "volume", "same size: a layer chosen before the frame stays the first");

        var start = new EditorSession(home);
        PixelRect t = start.RectOf("title"), m = start.RectOf("mute"), v = start.RectOf("volume");
        string untouched = home.Serialize();
        EditorSession By(string key, params string[] keys)
        {
            var one = new EditorSession(home);
            one.SelectMany(keys);
            one.ToggleKeyObject(key);
            return one;
        }
        void Stands(string what, EditorSession one, PixelRect title, PixelRect mute, PixelRect volume) =>
            Check(one.RectOf("title") == title && one.RectOf("mute") == mute && one.RectOf("volume") == volume &&
                one.KeyObject is not null && one.Undo() && !one.CanUndo && one.Document.Serialize() == untouched, "key object: " + what + ", one undo step");

        foreach (var align in Enum.GetValues<LayerAlign>())
        {
            s = By("mute", "title", "mute", "volume");
            s.AlignSelection(align);
            Stands($"{align} by Mute, which stays", s, LayerGeometry.Align(t, m, align), m, LayerGeometry.Align(v, m, align));
        }
        s = By("mute", "title", "mute", "volume");
        s.AlignSelection(LayerAlign.Right, toScreen: true);
        var moved = s.Document;
        s = new EditorSession(home);
        s.SelectMany(["title", "mute", "volume"]);
        s.AlignSelection(LayerAlign.Right, toScreen: true);
        Check(moved.Serialize() == s.Document.Serialize(), "key object: by the screen all go together, it too");

        s = By("mute", "title", "mute", "volume");
        s.SpaceSelection(LayerAxis.Vertical, 16);
        Stands("a gap of 16 px on both sides of it", s, t with { Y = 146 }, m, v with { Y = 300 });
        s = By("mute", "title", "mute", "volume");
        s.SpaceSelection(LayerAxis.Vertical);
        Stands("equal gaps are as wide as without it", s, t with { Y = 155 }, m, v with { Y = 291 });
        s = By("volume", "mute", "volume");
        s.StepSelectionGaps(LayerAxis.Horizontal, 10);
        s.StepSelectionGaps(LayerAxis.Horizontal, 1);
        Stands("a larger gap moves the one before it", s, t, m with { X = 101 }, v);
        s = By("volume", "mute", "volume");
        s.RemoveSelectionGaps(LayerAxis.Horizontal);
        Stands("no gap brings the one before to it", s, t, m with { X = 158 }, v);
        s = By("volume", "mute", "volume");
        s.MatchSelection(null);
        Stands("the size is its own, not the first one's", s, t, m with { Width = 440, Height = 40 }, v);

        // An even row and a grid
        var row = home.TidyLayers(["title", "mute", "volume"], TidyShape.Row);
        s = new EditorSession(row);
        s.SelectMany(["title", "mute", "volume"]);
        string middle = s.SelectedLayers.OrderBy(layer => layer.X).ElementAt(1).Key;
        s.ToggleKeyObject(middle);
        s.SpaceSmart(LayerAxis.Horizontal, 5);
        var even = s.Document;
        Check(s.RectOf(middle) == new EditorSession(row).RectOf(middle) && s.SelectionGap(LayerAxis.Horizontal) == 5 && s.Undo(), "key object: an even row closes up to it from both sides");
        s.SpaceSelection(LayerAxis.Horizontal, 5);
        Check(s.Document.Serialize() == even.Serialize(), "key object: a bar and a number in the field give the same");
        var grid = new EditorSession(home.DuplicateLayers(["mute", "title"], 300, 300).Document.TidyLayers(["mute", "title"], TidyShape.Row));
        var four = grid.Screens[0].Layers.Where(layer => layer.Key != "card" && layer.Key != "volume").Select(layer => layer.Key).ToList();
        grid = new EditorSession(grid.Document.TidyLayers(four, TidyShape.Grid));
        grid.SelectMany(four);
        string last = grid.SelectedLayers.OrderBy(layer => layer.Y).ThenBy(layer => layer.X).Last().Key;
        var corner = grid.RectOf(last);
        grid.ToggleKeyObject(last);
        grid.SpaceSelection(LayerAxis.Horizontal, 9);
        grid.SpaceSelection(LayerAxis.Vertical, 4);
        Check(grid.RectOf(last) == corner && grid.SelectionGap(LayerAxis.Horizontal) == 9 && grid.SelectionGap(LayerAxis.Vertical) == 4, "key object: a grid stays a grid round it");

        // When there is one
        s = new EditorSession(home);
        int told = 0;
        s.Changed += () => told++;
        s.Select("mute");
        s.ToggleKeyObject("mute");
        Check(s.KeyObject is null && !s.CanBeKeyObject("mute"), "key object: one layer has none");
        s.ToggleSelection("volume");
        s.ToggleKeyObject("title");
        Check(s.KeyObject is null && !s.CanBeKeyObject(null), "key object: only a selected layer");
        told = 0;
        s.ToggleKeyObject("mute");
        Check(s.KeyObject == "mute" && s.SizeSample == "mute" && told == 1 && !s.CanUndo && s.Document.Serialize() == untouched, "key object: it is not in the document nor in the history");
        s.ToggleSelection("title");
        Check(s.KeyObject == "mute", "key object: it stays while more layers come in");
        s.ToggleKeyObject("volume");
        Check(s.KeyObject == "volume", "key object: another one takes its place");
        s.ToggleKeyObject("volume");
        Check(s.KeyObject is null, "key object: the same one again is none");
        s.ToggleKeyObject("volume");
        s.SetMode(EditorMode.Logic);
        Check(s.KeyObject is null && !s.CanBeKeyObject("mute"), "key object: Logic has none");
        s.SetMode(EditorMode.Design);
        s.SelectMany(["title", "mute", "volume"]);
        s.ToggleSelection("volume");
        Check(s.KeyObject is null, "key object: taken out of the selection it is none");
        s.ToggleKeyObject("mute");
        s.ToggleSelection("title");
        s.ToggleSelection("title");
        Check(s.KeyObject is null, "key object: left alone it is none, others coming later do not bring it back");
        s.ToggleKeyObject("mute");
        s.DuplicateSelection();
        Check(s.KeyObject is null, "key object: copies have none");
        Reject(() => home.AlignLayers(["mute", "title"], LayerAlign.Left, keyObject: "volume"), "alignment by a layer that is not given");
        Reject(() => home.SpaceLayers(["mute", "title"], LayerAxis.Vertical, 5, "volume"), "gaps round a layer that is not given");
    }
}
