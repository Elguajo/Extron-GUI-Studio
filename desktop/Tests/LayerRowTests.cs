using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
using Extron.Studio.Core.Panels;
using Extron.Studio.Windows;

// The window's part of the first tools for layers: the list's drag (05-069), Alt+drag (05-070), lock and hide (05-071)
internal static partial class Program
{
    static void CheckLayerRows(string dir)
    {
        string file = Path.Combine(dir, "LayerRows.studio.json");
        File.WriteAllText(file, ReadHome());
        var window = new EditorWindow(file) { Width = 1200, Height = 800, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        try
        {
            window.View = new Camera(1, 0, 0);
            window.UpdateLayout();
            CheckRowDrag(window);
            CheckRowToggles(window);
        }
        finally { window.Close(); }
        // Not shown: a shown window that takes the mouse is told where the real one is, and a click becomes a drag
        window = new EditorWindow(file) { View = new Camera(1, 0, 0) };
        CheckAltCopy(window);
        CheckLockedOnCanvas(window);
        CheckHiddenPicture(window);
        window.Close();
        CheckClipboardKeys(file, dir);
        CheckGroupMouse(file);
        CheckDenseLayerRows(dir);
    }

    static void CheckDenseLayerRows(string dir)
    {
        string file = Path.Combine(dir, "DenseRows.sgdl");
        ProjectFile.Create(file, LargeProject(3, 1000)).Dispose();
        var window = new EditorWindow(file) { Width = 1200, Height = 800, ShowActivated = false, ShowInTaskbar = false };
        try
        {
            window.Show();
            window.UpdateLayout();
            var list = (ItemsControl)window.FindName("LayerRows");
            var scroll = (ScrollViewer)list.Template.FindName("LayerScroll", list);
            int Realized() => Enumerable.Range(0, list.Items.Count).Count(i => list.ItemContainerGenerator.ContainerFromIndex(i) is not null);
            Check(list.Items.Count == 1000 && Realized() is > 0 and < 100, "dense layer list: only visible rows are realized");
            double height = scroll.ExtentHeight / list.Items.Count;
            scroll.ScrollToVerticalOffset(height * 500);
            window.UpdateLayout();
            Check(list.ItemContainerGenerator.ContainerFromIndex(500) is not null && Realized() < 100, "dense layer list: scrolling realizes the middle without creating all rows");
            var key = ((SideRow)list.Items[500]).Key!;
            var next = ((SideRow)list.Items[501]).Key!;
            window.Session.Select(key);
            window.DragRow(key, new Point(40, height * 2));
            window.DropRow(new Point(40, height * 2));
            Check(((SideRow)list.Items[500]).Key == next && ((SideRow)list.Items[501]).Key == key &&
                window.Session.Undo(), "dense layer list: reorder uses the scrolled row index");
            window.Session.ShowScreen("p2");
            window.UpdateLayout();
            Check(list.Items.Count == 1000 && Realized() is > 0 and < 100 && ((SideRow)list.Items[0]).Key == "p2-l1000", "dense layer list: switching pages keeps virtualization");

            // Another page takes the rows that stand: their words, icon, ID and selection are its own, whatever the number of layers
            scroll.ScrollToTop();
            window.UpdateLayout();
            var stood = list.ItemContainerGenerator.ContainerFromIndex(3);
            bool Right(string page)
            {
                window.Session.ShowScreen(page);
                window.UpdateLayout();
                var layers = window.Session.Screen(page).Layers.Reverse().ToList();
                bool right = list.Items.Count == layers.Count;
                for (int i = 0; right && i < layers.Count; i++)
                {
                    var row = (SideRow)list.Items[i];
                    right = row.Key == layers[i].Key && row.Selected == window.Session.IsSelected(row.Key!);
                    if (list.ItemContainerGenerator.ContainerFromIndex(i) is not { } shown) continue;
                    var button = (Button)VisualTreeHelper.GetChild(shown, 0);
                    right &= Words(button).Any(word => word.Text == row.Name) && ReferenceEquals(button.DataContext, row);
                }
                return right;
            }
            static IEnumerable<TextBlock> Words(DependencyObject at) => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(at)).Select(i => VisualTreeHelper.GetChild(at, i))
                .SelectMany(child => child is TextBlock word ? [word] : Words(child));
            bool full = Right("p3") && ReferenceEquals(stood, list.ItemContainerGenerator.ContainerFromIndex(3));
            window.Session.SelectMany([.. window.Session.Screen("p3").Layers.Skip(7).Select(layer => layer.Key)]);
            window.Session.DeleteSelection();
            window.Session.Select(window.Session.Screen("p3").Layers[2].Key);
            Check(full && Right("p3") && Right("p1") && Right("p3") && Right("p2"), "dense layer list: pages of 1000 and 7 layers show their own rows in the views that stand");
            Check(window.Session.Undo() && !window.Session.CanUndo && Right("p3"), "dense layer list: undo brings the 993 rows back");
        }
        finally { window.Close(); }
    }

    static void CheckRowDrag(EditorWindow window)
    {
        var session = window.Session;
        var list = (ItemsControl)window.FindName("LayerRows");
        var mark = (Border)window.FindName("LayerMark");
        double height = list.ActualHeight / list.Items.Count;
        string document = session.Document.Serialize();
        Point Gap(double row) => new(40, row * height);

        session.Select("mute");
        window.DragRow("card", Gap(0.2));
        Check(window.RowDragging && session.Selection == "card" && mark.Visibility == Visibility.Visible && mark.Margin.Top == 0 && session.Document.Serialize() == document,
            "list drag: a row outside the selection goes alone, the line shows its place, the document waits");
        window.DragRow("card", Gap(2.1));
        Check(Math.Abs(mark.Margin.Top - (2 * height - 2)) < .01, "list drag: the line stands between the rows nearest to the mouse");
        window.EditKey(Key.Escape, ModifierKeys.None);
        window.DropRow(Gap(2.1));
        Check(!window.RowDragging && mark.Visibility == Visibility.Collapsed && !session.CanUndo, "list drag: Esc drops nothing");
        window.DragRow("card", Gap(0));
        window.DragRow("card", new(-200, 0));
        bool gone = mark.Visibility == Visibility.Collapsed;
        window.DropRow(new(-200, 0));
        Check(gone && !session.CanUndo, "list drag: let go beside the list it changes nothing");

        window.DragRow("card", Gap(0));
        window.DropRow(Gap(0));
        window.UpdateLayout();
        Check(Stack(session) == "title mute volume card" && ((SideRow)list.Items[0]).Key == "card" && session.Selection == "card" && session.Undo() && !session.CanUndo,
            "list drag: the row lands on top, one undo step");
        session.SelectMany(["card", "mute"]);
        window.DragRow("mute", Gap(0));
        window.DropRow(Gap(0));
        Check(Stack(session) == "title volume card mute" && session.Undo() && session.Document.Serialize() == document, "list drag: a selected row takes the selection along");
        session.SetMode(EditorMode.Logic);
        window.DragRow("card", Gap(0));
        Check(!window.RowDragging, "list drag: not in Logic");
        session.SetMode(EditorMode.Design);
    }

    static void CheckRowToggles(EditorWindow window)
    {
        var session = window.Session;
        var list = (ItemsControl)window.FindName("LayerRows");
        window.UpdateLayout();
        Button Toggle(string key, string name)
        {
            var row = list.Items.Cast<SideRow>().Single(item => item.Key == key);
            var button = (Button)VisualTreeHelper.GetChild(list.ItemContainerGenerator.ContainerFromItem(row), 0);
            return (Button)button.Template.FindName(name, button);
        }
        void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, button)); window.UpdateLayout(); }

        session.Select("volume");
        var toggle = Toggle("mute", "LockToggle");
        bool quiet = toggle.Visibility == Visibility.Hidden;
        Click(toggle);
        Check(quiet && toggle.Visibility == Visibility.Visible && session.Layer("mute")!.Locked && session.Selection == "volume" && (string)toggle.ToolTip == Loc.T("UnlockLayer"),
            "row lock: a click locks its layer, stays seen and leaves the selection");
        Click(toggle);
        Check(toggle.Visibility == Visibility.Hidden && !session.Layer("mute")!.Locked && session.Undo() && session.Undo() && !session.CanUndo, "row lock: a second click unlocks, two undo steps");
        toggle = Toggle("mute", "HideToggle");
        Click(toggle);
        Check(session.Layer("mute")!.Hidden && toggle.Visibility == Visibility.Visible && session.Undo() && !session.CanUndo, "row eye: a click hides its layer, one undo step");
        // The commands: one step for all the selected
        session.SelectMany(["mute", "title"]);
        window.EditKey(Key.D2, ModifierKeys.Control);
        bool both = session.Layer("mute")!.Locked && session.Layer("title")!.Locked && window.CommandOf("LockLayer").Text == Loc.T("UnlockLayer");
        window.EditKey(Key.D2, ModifierKeys.Control);
        Check(both && !session.Layer("title")!.Locked && session.Undo() && session.Undo() && !session.CanUndo, "Ctrl+2 locks and unlocks the selection");
        window.EditKey(Key.D3, ModifierKeys.Control);
        Check(session.SelectionHidden && session.Undo() && !session.CanUndo, "Ctrl+3 hides the selection");
        session.Select(null);
        Check(!window.CommandOf("LockLayer").Can && !window.CommandOf("HideLayer").Can, "nothing selected: nothing to lock or hide");
    }

    static void CheckAltCopy(EditorWindow window)
    {
        var session = window.Session;
        string document = session.Document.Serialize();
        var mute = session.RectOf("mute");
        var at = new Point(mute.X + 20, mute.Y + 20);
        Picture Shot() => new(window);

        session.Select("mute");
        window.Press(at, ModifierKeys.Alt);
        window.DragTo(at + new Vector(100, 0), ModifierKeys.Alt);
        window.ChangeModifiers(ModifierKeys.Alt | ModifierKeys.Shift);
        using (var shot = Shot())
            Check(shot.Same(mute.X + 8, mute.Y + 33) && shot.Same(mute.X + 108, mute.Y + 33) && session.Document.Serialize() == document, "Alt+drag: the button stays drawn and its copy goes with the mouse");
        window.Release();
        string copy = session.Selection!;
        Check(copy != "mute" && session.RectOf("mute") == mute && session.RectOf(copy) == mute with { X = mute.X + 100 } && ((ItemsControl)window.FindName("LayerRows")).Items.Count == 5,
            "Alt+drag: the copy lands 100 px to the right, selected and in the list");
        window.EditKey(Key.D, ModifierKeys.Control);
        Check(session.RectOf(session.Selection!) == mute with { X = mute.X + 200 }, "Ctrl+D after it: a third button another 100 px to the right");
        Check(session.Undo() && session.Undo() && !session.CanUndo && session.Document.Serialize() == document, "Alt+drag and Ctrl+D: a step each");

        session.Select("mute");
        window.Press(at, ModifierKeys.Alt);
        window.Release();
        window.Press(at, ModifierKeys.Alt);
        window.DragTo(at + new Vector(60, 0), ModifierKeys.Alt);
        window.DragTo(at, ModifierKeys.Alt);
        window.Release();
        Check(!session.CanUndo && session.Selection == "mute", $"Alt+click, and a copy brought back to its original, make none ({session.CanUndo}, {session.Selection}, {session.RectOf(session.Selection!)})");
        window.Press(at, ModifierKeys.Alt);
        window.DragTo(at + new Vector(60, 0), ModifierKeys.Alt);
        window.EditKey(Key.Escape, ModifierKeys.Alt);
        window.Release();
        Check(!window.Gesture && !session.CanUndo && session.Document.Serialize() == document, "Alt+drag: Esc makes no copy");

        // Snapping: 3 px from the left side of the title. Alt from the press says nothing about it, let go and pressed again it does
        double left = session.RectOf("title").X - mute.X + 3;
        int Landed(params ModifierKeys[] after)
        {
            session.Select("mute");
            window.Press(at, after[0]);
            foreach (var keys in after) window.DragTo(at + new Vector(left, 150), keys);
            window.Release();
            int x = session.RectOf(session.Selection!).X;
            session.Undo();
            return x - session.RectOf("title").X;
        }
        Check(Landed(ModifierKeys.None) == 0 && Landed(ModifierKeys.None, ModifierKeys.Alt) == 3, "a plain drag snaps, Alt pressed on the way switches it off as before");
        Check(Landed(ModifierKeys.Alt) == 0 && Landed(ModifierKeys.Alt, ModifierKeys.None, ModifierKeys.Alt) == 3, "a copy snaps too, Alt pressed anew switches it off");
    }

    static void CheckLockedOnCanvas(EditorWindow window)
    {
        var session = window.Session;
        session.Lock(["mute"], true);
        string document = session.Document.Serialize();
        var mute = session.RectOf("mute");
        var at = new Point(mute.X + 20, mute.Y + 20);
        session.Select(null);
        window.Press(at, ModifierKeys.None);
        window.Release();
        Check(session.Selection == "card", "locked: a click takes the layer behind it");
        window.Press(new(mute.X - 30, mute.Y - 30), ModifierKeys.Control);
        window.Release();
        var frame = new MarqueeTool(session, window.View, 5, 5, false);
        frame.Update(window.View, 1000, 700);
        Check(frame.Keys.SequenceEqual(["card", "title", "volume"]), "locked: the selection frame leaves it out");
        frame.Dispose();

        session.Select("mute");
        Check(SceneLayout.GripAt(session, window.View, mute.X, mute.Y) == Grip.None && window.InspectorPanel.Sections[0].Rows[0] is FieldPair { LeftProperty: null, RightProperty: null },
            "locked: selected in the list it has no grips, its place is only read");
        window.EditKey(Key.Right, ModifierKeys.None);
        session.SelectMany(["mute", "volume"]);
        var volume = session.RectOf("volume");
        var on = new Point(volume.X + 60, volume.Y + volume.Height / 2);
        window.Press(on, ModifierKeys.None);
        window.DragTo(on + new Vector(50, 0), ModifierKeys.None);
        window.Release();
        Check(session.Document.Serialize() == document && ((TextBlock)window.FindName("Status")).Text == Loc.Format("LockedTip", " (Ctrl+2)"),
            "locked: a drag of a selection with it moves nothing and says why");
        session.Lock(["mute"], false);
        session.Undo();
        session.Undo();
        Check(!session.CanUndo, "locked: only the lock itself was in the history");
    }

    static void CheckHiddenPicture(EditorWindow window)
    {
        var session = window.Session;
        var mute = session.RectOf("mute");
        using var shown = new Picture(window);
        session.Hide(["mute"], true);
        session.Select(null);
        using (var hidden = new Picture(window))
            Check(shown.At(mute.X + 8, mute.Y + 33) != hidden.At(mute.X + 8, mute.Y + 33) && hidden.At(mute.X + 8, mute.Y + 33) == hidden.At(mute.X - 10, mute.Y + 33),
                "hidden: the canvas shows what is behind the layer");
        var (ready, text) = ExportWindow.Check(session.Document);
        Check(ready && text.Contains(Loc.Format("NativeHidden", "Mute")) && !ExportWindow.Check(session.Document.HideLayers(["mute"], false)).Text.Contains(Loc.Format("NativeHidden", "Mute")),
            "hidden: the export says which layers the panel will show");
        session.Undo();
    }

    // What the window paints, read by its pixels
    private sealed class Picture : IDisposable
    {
        private readonly SkiaSharp.SKBitmap bitmap = new(1280, 800);
        private readonly SkiaSharp.SKColor normal = SkiaSharp.SKColor.Parse("#284266");
        public Picture(EditorWindow window) { using var canvas = new SkiaSharp.SKCanvas(bitmap); window.Paint(canvas); }
        public SkiaSharp.SKColor At(int x, int y) => bitmap.GetPixel(x, y);
        public bool Same(int x, int y) => At(x, y) == normal;
        public void Dispose() => bitmap.Dispose();
    }
}
