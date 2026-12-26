using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
using Extron.Studio.Windows;

// The window's part of cut, copy and paste (05-075) and of groups (05-076)
internal static partial class Program
{
    // The user's clipboard stays as it is
    private sealed class HeldLayers : ILayerClipboard
    {
        public string? Text { get; set; }
        public bool Busy { get; set; }
        public bool HasLayers => Text is not null;
        public string? Read() => Busy ? null : Text;
        public bool Write(string layers) { if (!Busy) Text = layers; return !Busy; }
    }

    static void CheckClipboardKeys(string file, string dir)
    {
        const ModifierKeys ctrl = ModifierKeys.Control, shift = ModifierKeys.Shift, alt = ModifierKeys.Alt;
        var held = new HeldLayers();
        var window = new EditorWindow(file) { View = new Camera(1, 0, 0), LayerClipboard = held };
        var session = window.Session;
        string before = session.Document.Serialize();
        string Said() => ((TextBlock)window.FindName("Status")).Text;

        Check(!window.EditKey(Key.C, ctrl) && !window.EditKey(Key.X, ctrl) && !window.EditKey(Key.V, ctrl) && !window.CommandOf("PasteLayers").Can, "nothing selected, nothing copied: the keys do nothing");
        session.Select("mute");
        var rect = session.RectOf("mute");
        Check(window.EditKey(Key.C, ctrl) && !session.CanUndo && window.EditKey(Key.V, ctrl | shift) && session.Selection != "mute" && session.RectOf(session.Selection!) == rect && session.Undo() && !session.CanUndo,
            "Ctrl+C, Ctrl+Shift+V: a copy on the same place, one undo step");
        window.EditKey(Key.V, ctrl);
        window.EditKey(Key.V, ctrl);
        Check(session.Screens[0].Layers.Count == 6 && session.RectOf(session.Selection!) is var last && last.Width == rect.Width && last != rect && session.Undo() && session.Undo(), "Ctrl+V twice: two copies");
        window.EditKey(Key.V, ctrl | alt | shift);
        Check(!session.CanUndo && Said() == Loc.T("PagesHaveIt"), "Ctrl+Alt+Shift+V: the only page has the layer, the status line says so");
        session.Select("mute");
        Check(window.EditKey(Key.X, ctrl) && session.OwnerOf("mute") is null && window.EditKey(Key.V, ctrl | shift) && session.RectOf("mute") == rect && session.Undo() && session.Undo() && session.Document.Serialize() == before,
            "Ctrl+X, Ctrl+Shift+V: the same layer is back");
        held.Busy = true;
        session.Select("title");
        window.EditKey(Key.X, ctrl);
        Check(session.OwnerOf("title") is not null && !session.CanUndo && Said() == Loc.T("CopyFailed"), "a busy clipboard: the cut layer stays, the status line says why");
        held.Busy = false;

        // Another tab, and what is no longer Studio's
        session.Select("mute");
        window.EditKey(Key.C, ctrl);
        string second = Path.Combine(dir, "ClipboardOther.studio.json");
        File.WriteAllText(second, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json")));
        window.Open(second);
        Check(window.Session != session && window.EditKey(Key.V, ctrl | shift) && window.Session.RectOf("mute") == rect && window.Session.Screen("home").Layers.Count == 2, "paste in another tab");
        window.EditKey(Key.V, ctrl | alt | shift);
        Check(window.Session.Screen("home").Layers.Count == 3 && window.Session.Screen("audio").Layers.Count == 2 && window.Session.Undo() && window.Session.Undo() && !window.Session.CanUndo, "Ctrl+Alt+Shift+V: every page");
        held.Text = "something else";
        window.EditKey(Key.V, ctrl);
        Check(!window.Session.CanUndo && Said() == Loc.T("CopyFailed"), "a broken clip changes nothing");
        window.Session.SetMode(EditorMode.Logic);
        Check(!window.CommandOf("PasteLayers").Can && !window.CommandOf("CopyLayers").Can, "Logic: nothing to copy or paste while no button is selected");
        window.Close();

        // The keys of everything back
        window = new EditorWindow(file) { View = new Camera(1, 0, 0), LayerClipboard = held };
        session = window.Session;
        session.SelectMany(["card", "mute"]);
        window.EditKey(Key.D2, ctrl);
        window.EditKey(Key.D3, ctrl);
        session.Select(null);
        Check(session.Layer("card") is { Locked: true, Hidden: true } && window.EditKey(Key.D2, ctrl | alt) && window.EditKey(Key.D3, ctrl | alt) && session.Document.Serialize() == before && !window.EditKey(Key.D3, ctrl | alt),
            "Ctrl+Alt+2 and Ctrl+Alt+3: everything unlocked and shown");
        Check(window.IconOf("cmd:UnlockAll") is not null, "unlock all has a picture");
        window.Close();
    }

    static void CheckGroupMouse(string file)
    {
        const ModifierKeys ctrl = ModifierKeys.Control, shift = ModifierKeys.Shift;
        var window = new EditorWindow(file) { View = new Camera(1, 0, 0), LayerClipboard = new HeldLayers() };
        var session = window.Session;
        string before = session.Document.Serialize();
        Point In(string key) => new(session.RectOf(key).X + 20, session.RectOf(key).Y + 20);
        void Click(string key, ModifierKeys modifiers = ModifierKeys.None, bool twice = false) { window.Press(In(key), modifiers, twice); window.Release(); }

        session.SelectMany(["mute", "volume"]);
        Check(window.EditKey(Key.G, ctrl) && !window.EditKey(Key.G, ctrl) && session.GroupOf("mute").Count == 2, "Ctrl+G groups, once");
        session.Select(null);
        Click("mute");
        Check(session.Selected.SequenceEqual(["volume", "mute"]), "a click on the canvas takes the group");
        var (mute, volume) = (session.RectOf("mute"), session.RectOf("volume"));
        session.Select(null);
        window.Press(In("volume"), ModifierKeys.None);
        window.DragTo(In("volume") + new Vector(0, 200), ModifierKeys.Control);
        window.Release();
        Check(session.RectOf("mute").Y - mute.Y == session.RectOf("volume").Y - volume.Y && session.RectOf("mute").Y > mute.Y + 150 && session.Undo(), "a drag of one layer moves the group");
        Click("title");
        Click("mute", ctrl);
        Check(session.Selected.SequenceEqual(["mute"]), "Ctrl+click takes one layer");
        Click("volume");
        Check(session.Selected.SequenceEqual(["volume"]), "inside the group the next click takes one layer");
        Click("title");
        Click("mute");
        Click("mute", twice: true);
        Check(session.Selected.SequenceEqual(["mute"]), "a double click goes inside the group");
        Click("title");
        Click("volume", shift);
        bool three = session.Selected.Count == 3;
        Click("volume", shift);
        Check(three && session.Selected.SequenceEqual(["title"]), "Shift+click adds the group and takes it out");
        session.Select(null);
        // Round Mute alone, from the card's free corner outside the panel's layers
        window.Press(new(mute.X - 3, 805), ModifierKeys.None);
        window.Release();
        var frame = new MarqueeTool(session, new Camera(1, 0, 0), mute.X - 10, mute.Y - 10, false);
        frame.Update(new Camera(1, 0, 0), mute.X + mute.Width + 5, mute.Y + mute.Height + 5);
        frame.Commit();
        Check(session.Selected.OrderBy(key => key).SequenceEqual(["mute", "volume"]), "a frame round one layer takes its group");
        Click("title");
        Click("mute");
        Check(window.EditKey(Key.G, ctrl | shift) && !session.CanUngroup && session.Document.Serialize() == before, "Ctrl+Shift+G takes it apart");
        window.Close();
    }
}
