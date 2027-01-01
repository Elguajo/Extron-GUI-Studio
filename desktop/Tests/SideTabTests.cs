using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Editor.Core.Panels;
using Editor.Windows;

// 05-062: the side panels share one place as tabs, and their width is pulled by the inner edge
internal static partial class Program
{
    static void CheckSideTabs()
    {
        // The rules alone
        Check(SideDock.Over(100, 0, 0, 0, 256, 500) && !SideDock.Over(24, 50, 0, 0, 256, 500) && !SideDock.Over(232, 50, 0, 0, 256, 500) && !SideDock.Over(100, 501, 0, 0, 256, 500) &&
            !SideDock.Over(18, 50, 0, 0, 36, 500), "side tabs: over the middle of the other panel, not at its edges nor over a folded one");
        Check(SideDock.Width(300, 200, 256, 1920) == 300 && SideDock.Width(50, 200, 256, 1920) == 200 && SideDock.Width(900, 200, 256, 1920) == 480 &&
            SideDock.Width(900, 200, 256, 1000) == 340 && SideDock.Width(900, 200, 256, 600) == 256 && SideDock.Width(256, 200, 256, 0) == 256, "side width: between the least and the widest, less in a small window");

        var saved = AppSettings.Current;
        saved.Panels.Clear();
        saved.SideTab = null;
        saved.Toolbar = null;
        saved.Language = "en";
        var window = new EditorWindow(System.IO.Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json")) { ShowActivated = false, ShowInTaskbar = false, Width = 1440, Height = 900 };
        window.Show();
        ChangeDpi(window, 96);
        window.UpdateLayout();
        T Part<T>(string name) => (T)window.FindName(name);
        Card left = Part<Card>("LeftPanel"), right = Part<Card>("RightPanel"), arrange = Part<Card>("ArrangeBar");
        var space = Part<Grid>("Workspace");
        var strip = Part<Border>("ControlStrip");
        static IEnumerable<T> Visuals<T>(DependencyObject at) where T : DependencyObject => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(at))
            .Select(i => VisualTreeHelper.GetChild(at, i)).SelectMany(child => Visuals<T>(child).Prepend(child)).OfType<T>();
        T Named<T>(DependencyObject root, string id) where T : DependencyObject => Visuals<T>(root).First(part => AutomationProperties.GetAutomationId(part) == id);
        var zone = Named<Border>(space, "DockZone");
        void Settle() { window.UpdateLayout(); window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); }
        Rect At(FrameworkElement card) { Settle(); return new(card.TranslatePoint(new Point(), space), card.RenderSize); }
        RadioButton Tab(Card owner, Card of) => Named<RadioButton>(owner, $"{owner.Name}.{of.Name}Tab");
        void Drag(Card card, Point to, bool tab = false) { var at = At(card); window.StartSide(card.Name, new(at.X + 40, at.Y + 12), tab); window.DragSide(to); Settle(); }
        double wide = space.ActualWidth, tall = space.ActualHeight, above = strip.ActualHeight;
        Rect Column(double x, double width) => new(x, -above, width, tall + above);
        string Before() => window.Session.Document.Serialize();
        string untouched = Before();
        var view = window.View;
        Settle();
        Check(!Tab(left, left).IsVisible && !Tab(right, right).IsVisible, "side tabs: none while each panel has its own place");

        // Let go over the other panel
        Drag(left, new(wide - 140, 300));
        Check(zone.IsVisible && At(zone) == Column(wide - 276, 276), "side tabs: over the other panel the zone takes all of it");
        window.EndSide();
        Settle();
        Check(!zone.IsVisible && left.IsVisible && !right.IsVisible && At(left) == Column(wide - 276, 276) && saved.SideTab == "LeftPanel", "side tabs: the one let go stands there in front, as wide as the wider of the two");
        Check(At(strip) is { X: 0 } bar && bar.Width == wide - 276 && At(arrange).X == 0 && window.View.Scale >= view.Scale, "side tabs: the canvas gets the room of the other side");
        Check(Tab(left, left) is { IsVisible: true, IsChecked: true } && Tab(left, right) is { IsVisible: true, IsChecked: false } &&
            (string)Tab(left, left).Content == "Pages and layers" && (string)Tab(left, right).Content == "Inspector", "side tabs: both are named, the shown one is chosen");
        Rect one = At(Tab(left, left)), two = At(Tab(left, right));
        Check(one.Right <= two.X && two.Right < At(left).Right - 28, $"side tabs: the tabs and the fold button do not cover each other ({two.Right:0}, {At(left).Right:0})");

        // Choosing
        Tab(left, right).IsChecked = true;
        Check(At(right) == Column(wide - 276, 276) && !left.IsVisible && Tab(right, right).IsChecked == true && Tab(right, left).IsChecked == false && Tab(left, left).IsChecked == true, "side tabs: the other tab shows its panel in the same place");
        window.ShowSide("LeftPanel");
        Settle();
        window.Session.Select("open-audio");
        Settle();
        Check(left.IsVisible && !right.IsVisible, "side tabs: a selection does not change the tab");
        // With the list in sight the name is typed in its row (05-134)
        Part<System.Windows.Controls.Primitives.ToggleButton>("LayersHead").IsChecked = false;
        window.CommandOf("RenameLayer").Run();
        Settle();
        Part<System.Windows.Controls.Primitives.ToggleButton>("LayersHead").IsChecked = true;
        Check(right.IsVisible && !left.IsVisible, "side tabs: a command that needs the inspector brings it forward");
        Check(window.CommandOf("InspectorBar").On!() && !window.CommandOf("LayersBar").On!(), "side tabs: the menu ticks the panel that is seen");
        window.CommandOf("LayersBar").Run();
        Settle();
        Check(left.IsVisible && window.CommandOf("LayersBar").On!(), "side tabs: and its command brings the other one");
        window.CommandOf("CustomizeSections").Run();
        Settle();
        Check(right.IsVisible, "side tabs: filling the inspector shows it");
        window.ShowSide("LeftPanel");
        Settle();
        Check(!Part<Card>("CustomizeCard").IsVisible && left.IsVisible, "side tabs: the list goes away with the inspector");

        // A field being typed into is applied before it goes
        window.ShowSide("RightPanel");
        Settle();
        var width = Visuals<TextBox>(window).First(field => Equals(field.Tag, "W") && field.IsVisible);
        double was = window.Session.RectOf("open-audio").Width;
        if (width.Focus())
        {
            width.Text = (was + 10).ToString();
            window.ShowSide("LeftPanel");
            Settle();
            Check(window.Session.RectOf("open-audio").Width == was + 10, "side tabs: what was typed is applied when its tab goes behind");
            window.Session.Undo();
        }
        window.ShowSide("LeftPanel");

        // Folding, floating, Try and the canvas alone are for both
        window.CommandOf("LayersBar").Run();
        Check(At(left) == Column(wide - 36, 36) && !right.IsVisible && !Tab(left, left).IsVisible, "side tabs: folded, one narrow column for the two");
        window.CommandOf("InspectorBar").Run();
        Check(At(right) == Column(wide - 276, 276) && !left.IsVisible, "side tabs: a command opens the column with its panel");
        Drag(right, new(600, 200));
        window.EndSide();
        var free = At(right);
        Check(!right.Flat && !left.IsVisible && saved.SideTab == "RightPanel" && At(strip).Width == wide, "side tabs: the head takes both off");
        window.ShowSide("LeftPanel");
        Check(At(left).TopLeft == free.TopLeft && !left.Flat && !right.IsVisible, "side tabs: the floating ones share the place too");
        window.CommandOf("TryCommand").Run();
        Settle();
        bool hidden = !left.IsVisible && !right.IsVisible;
        window.CommandOf("TryCommand").Run();
        Settle();
        Check(hidden && left.IsVisible && !right.IsVisible, "side tabs: Try hides them, then the same tab is back");
        window.DetachSide("LeftPanel", false, DockSide.Left);
        Check(At(left) == Column(0, 276) && At(arrange).X == 276, "side tabs: both docked at the left");

        // A tab taken off
        Drag(left, new(700, 300), tab: true);
        Check(left is { IsVisible: true, Flat: false } && At(left).Width == 256 && right.IsVisible && At(right) == Column(0, 276) && saved.SideTab is null, "side tabs: a tab pulled off takes its panel out, with its own width");
        window.EndSide(cancel: true);
        Check(saved.SideTab == "LeftPanel" && At(left) == Column(0, 276) && !right.IsVisible, "side tabs: the mouse taken away puts it back into the tabs");
        window.StartSide("LeftPanel", new(40, 10), tab: true);
        window.DragSide(new(41, 10));
        window.EndSide();
        Check(saved.SideTab == "LeftPanel", "side tabs: a click on a tab takes nothing off");
        Drag(left, new(700, 300), tab: true);
        window.EndSide();
        Check(!left.Flat && right.Flat && AppSettings.Load(AppSettings.DefaultPath) is { SideTab: null } apart && apart.Panels["LeftPanel"].Floating && !apart.Panels["RightPanel"].Floating, "side tabs: let go there it floats, the other one stays");
        // Onto a floating panel
        Drag(right, new(At(left).X + 120, 340));
        window.EndSide();
        Check(right is { IsVisible: true, Flat: false } && !left.IsVisible && saved.SideTab == "RightPanel" && At(strip).Width == wide, "side tabs: a floating panel takes another one in");

        // The menu of the head and the menu Window
        string Menu() => string.Join(" | ", window.SideMenu("RightPanel").Items.Cast<MenuItem>().Select(item => (string)item.Header));
        Check(Menu().StartsWith("Detach | Own window | Dock left | Dock right | Separate tabs | Collapse", StringComparison.Ordinal), "side tabs: the head's menu separates them: " + Menu());
        window.SplitSides();
        Check(At(left) == Column(0, 256) && At(right) == Column(wide - 276, 276), "side tabs: separated, each is at its own edge");
        window.CommandOf("SideTabs").Run();
        Settle();
        Check(window.CommandOf("SideTabs").On!() && At(left) == Column(wide - 276, 276) && !right.IsVisible && Menu().Contains("Separate tabs"), "side tabs: the command puts the lists into the inspector's place");
        window.CommandOf("DetachInspector").Run();
        Check(!right.Flat && right.IsVisible && left.Flat && left.IsVisible && saved.SideTab is null, "side tabs: a detach command takes out the panel it names");
        window.ResetBars();

        // The width. A small screen, as GitHub's, makes the window narrower than asked: then two wide panels are narrower too
        double most = Math.Min(SideDock.Widest, Math.Round((wide - SideDock.Between) / 2));
        Thumb Edge(Card card) => Named<Thumb>(space, card.Name + "Edge");
        Check(At(Edge(left)) is { X: 254, Width: 6 } && At(Edge(right)) is var inner && inner.X == wide - 276 - 4 && inner.Height == tall, "side width: an edge on the canvas's side of each panel");
        window.WidenSide("LeftPanel", 330);
        Check(At(left) == Column(0, 330) && At(strip).X == 330 && At(arrange).X == 330 && At(Edge(left)).X == 328 && At(right) == Column(wide - 276, 276), "side width: the panel follows its edge, and what stands beside it");
        window.EndWiden();
        window.WidenSide("RightPanel", wide - 352);
        window.EndWiden();
        Check(At(right) == Column(wide - 352, 352) && AppSettings.Load(AppSettings.DefaultPath).Panels["LeftPanel"].Width == 330, "side width: the right one grows to the left; the widths are saved");
        window.WidenSide("LeftPanel", 20);
        double least = At(left).Width;
        window.WidenSide("LeftPanel", 5000);
        Check(least == 200 && At(left).Width == most, $"side width: not less than 200, not more than {most:0} in {wide:0}");
        window.WidenSide("LeftPanel", 330);
        window.CommandOf("SideTabs").Run();
        Check(At(left).Width == 352, "side width: tabs are as wide as the wider panel");
        window.WidenSide("LeftPanel", wide - 300);
        window.EndWiden();
        window.ShowSide("RightPanel");
        Check(At(right) == Column(wide - 300, 300), "side width: tabs change it together");
        window.CommandOf("InspectorBar").Run();
        Settle();
        Check(!Edge(left).IsVisible && !Edge(right).IsVisible, "side width: a folded column has no edge to pull");
        window.CommandOf("InspectorBar").Run();
        window.UsualSide("RightPanel");
        Check(At(right).Width == 276, "side width: a double click gives the usual one back");
        window.DetachSide("RightPanel", true);
        double pulled = Math.Min(400, most);
        window.WidenSide("RightPanel", At(right).X + pulled);
        window.EndWiden();
        Check(At(right).Width == pulled && At(Edge(right)).X == At(right).Right - 2, "side width: a floating panel is pulled by its right edge");
        window.DetachSide("RightPanel", false, DockSide.Right);
        window.SplitSides();
        window.WidenSide("LeftPanel", 480);
        window.WidenSide("RightPanel", wide - 480);
        window.EndWiden();
        window.Width = 1000;
        Settle();
        double narrow = space.ActualWidth;
        Check(At(left).Width == Math.Round(Math.Max(256, (narrow - 320) / 2)) && At(strip).Width >= 320, $"side width: in a narrow window both give way to the canvas ({At(strip).Width:0} of {narrow:0})");
        window.Width = 1440;
        Check(At(left).Width == most, "side width: and are back in a wide one");

        // Both themes and languages, the least width
        window.CommandOf("SideTabs").Run();
        window.WidenSide("LeftPanel", space.ActualWidth);
        foreach (string language in Loc.Languages)
        {
            Loc.Instance.Language = language;
            Settle();
            Check(At(left).Width == 252 && At(Tab(left, right)).Right <= At(left).Right - 32, $"side tabs: both names fit the narrowest panel, {language} ({At(Tab(left, right)).Right - At(left).X:0} of 252)");
        }
        Loc.Instance.Language = "en";
        Check(Before() == untouched, "side tabs: the project is not touched");
        window.EndWiden();
        window.Close();

        // Another start
        window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false, Width = 1440, Height = 900 };
        window.Show();
        ChangeDpi(window, 96);
        window.UpdateLayout();
        (left, right, space) = ((Card)window.FindName("LeftPanel"), (Card)window.FindName("RightPanel"), (Grid)window.FindName("Workspace"));
        Check(left.IsVisible && !right.IsVisible && At(left).Width == 252, "side tabs: the next start opens them the same");
        window.ResetBars();
        Check(left.IsVisible && right.IsVisible && At(left).Width == 256 && saved.SideTab is null && saved.Panels.Count == 0, "side tabs: reset gives each its own place and width");
        window.Close();
        string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"side-tabs-{Environment.ProcessId}.json");
        System.IO.File.WriteAllText(file, """{ "SideTab": "ZoomBar" }""");
        Check(AppSettings.Load(file).SideTab is null, "side tabs: an unknown name in the settings is not a tab");
        System.IO.File.Delete(file);
    }
}
