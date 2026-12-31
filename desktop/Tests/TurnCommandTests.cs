using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Editor.Core.Model;
using Editor.Windows;

// 05-126: Rotate and flip in the menu and in the inspector. The operations are checked in CoreTests/TurnTests.cs.
internal static partial class Program
{
    static void CheckTurnCommands()
    {
        var window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false, Left = -20000, Top = 0, Width = 1440, Height = 900, WindowStartupLocation = WindowStartupLocation.Manual };
        window.Show();
        window.UpdateLayout();
        var w = window.Session;
        string[] all = ["RotateRight", "FlipHorizontal", "FlipVertical"], two = ["mute", "volume"];
        Check(LinesOf(window, "GroupTurn") == string.Join(" ", all), "turn menu: right, horizontal, vertical");
        foreach (string[] layers in new string[][] { ["volume"], two })
        {
            string group = $"turn menu, {string.Join(" and ", layers)}";
            CheckLine(window, group, "RotateRight", layers, (d, keys) => d.TurnLayers(keys, LayerTurn.Right));
            CheckLine(window, group, "FlipHorizontal", layers, (d, keys) => d.TurnLayers(keys, LayerTurn.FlipHorizontal), Key.H, ModifierKeys.Shift);
        }
        CheckLine(window, "turn menu", "FlipVertical", two, (d, keys) => d.TurnLayers(keys, LayerTurn.FlipVertical), Key.V, ModifierKeys.Shift);
        CheckAway(window, "turn menu", two, all);
        window.Close();

        // The row of the inspector
        window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false, Left = -20000, Top = 0, Width = 1440, Height = 900, WindowStartupLocation = WindowStartupLocation.Manual };
        window.Show();
        w = window.Session;
        Button[] Buttons() { window.UpdateLayout(); return [.. Below(window).OfType<TurnButtons>().Where(row => row.IsVisible).SelectMany(row => row.Children.OfType<Button>())]; }
        static IEnumerable<DependencyObject> Below(DependencyObject from) =>
            Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(from)).Select(i => VisualTreeHelper.GetChild(from, i)).SelectMany(child => Below(child).Prepend(child));
        string On() => string.Join(" ", Buttons().Select(button => button.IsEnabled ? "on" : "off"));

        w.Select(null);
        Check(Buttons().Length == 0, "inspector: a screen has no turns");
        w.Select("card");
        Check(On() == "on off off" && (string)Buttons()[1].ToolTip == "Flip horizontal (Shift+H) · nothing would change", $"inspector: a shape by itself is only turned, the tooltip says why ({On()})");
        w.Select("volume");
        Check(On() == "on on off", $"inspector: a slider that runs across has no other side below ({On()})");
        var start = w.RectOf("volume");
        Buttons()[0].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Check(w.RectOf("volume") == new PixelRect(530, 30, 40, 440) && On() == "on off on", $"inspector: a click turns the slider, now it runs down ({w.RectOf("volume")}, {On()})");
        Check(window.InspectorPanel.Sections.First(section => section.Key == "Appearance").Rows.OfType<FieldPair>().First().LeftValue == "top-to-bottom", "inspector: the direction beside it is the new one");
        Check(w.Undo() && w.RectOf("volume") == start && On() == "on on off", "inspector: undo gives the slider and the buttons back");
        w.SelectMany(two);
        Check(On() == "on on on", $"inspector: two layers have all three ({On()})");
        w.Lock(["volume"], true);
        w.SelectMany(two);
        Check(On() == "off off off", $"inspector: a locked layer stops them ({On()})");
        w.Undo();
        w.SetRect("card", new(100, 100, 50, 50));
        w.Select("card");
        Check(On() == "off off off", "inspector: a square shape looks the same whatever is done");
        w.Undo();  // an unsaved change would have Close ask about it
        window.Close();
    }
}
