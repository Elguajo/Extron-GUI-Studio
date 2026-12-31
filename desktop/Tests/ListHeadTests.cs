using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Editor.Core.Model;
using Editor.Windows;

// 05-122: the lists of the left panel fold to their heads, and the search takes the place of both
internal static partial class Program
{
    static void CheckListHeads(string dir)
    {
        string file = Path.Combine(dir, "ListHeads.studio.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json"), file);
        var saved = AppSettings.Current;
        saved.Panels.Clear();
        saved.SideTab = null;
        saved.Toolbar = null;
        saved.ScreensFolded = saved.LayersFolded = false;
        saved.Language = "en";
        EditorWindow Open()
        {
            var opened = new EditorWindow(file) { Width = 1200, Height = 800, ShowActivated = false, ShowInTaskbar = false };
            opened.Show();
            ChangeDpi(opened, 96);
            return opened;
        }
        var window = Open();
        T Part<T>(string name) => (T)window.FindName(name);
        void Settle() { window.UpdateLayout(); window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); }
        void Click(ButtonBase button)
        {
            if (button is ToggleButton toggle) toggle.IsChecked = toggle.IsChecked != true;  // as a real click does first
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
            Settle();
        }
        FrameworkElement Of(string name) => Part<FrameworkElement>(name);
        double Top(string name) => Of(name).TranslatePoint(new Point(), Of("LeftGrid")).Y;
        try
        {
            Settle();
            var screens = Part<ToggleButton>("ScreensHead");
            var layers = Part<ToggleButton>("LayersHead");
            var rows = Of("ScreenRows");
            Check((string)screens.Content == "Screens" && (string)layers.Content == "Layers" && rows.IsVisible && Of("LayerRows").IsVisible, "list heads: both lists open at first");
            // The list of screens ends with its last row, the layers begin right under the line
            double gap = Top("LayersPanel") - (Top("ScreenRows") + rows.ActualHeight);
            Check(rows.ActualHeight > 100 && gap is >= 8 and < 24, $"list heads: the screens take no more than their rows ({rows.ActualHeight}, {gap})");
            double open = Top("LayersHead"), line = Top("LayersPanel");

            window.Session.ShowScreen("audio");
            Click(screens);
            Check(saved.ScreensFolded && !rows.IsVisible && (string)screens.Content == "Audio" && !Of("Split").IsEnabled && Top("LayersHead") < 70 && Of("NewScreenButton").IsVisible && Of("LayerSearchButton").IsVisible,
                $"list heads: folded screens are named by the one shown, the layers come up, both buttons stay ({Top("LayersHead")})");
            window.Session.ShowScreen("home");
            Settle();
            Check((string)screens.Content == "Home", "list heads: the name follows the screen");
            // As a screen reader does: it turns the head without a click
            ((System.Windows.Automation.Provider.IToggleProvider)new System.Windows.Automation.Peers.ToggleButtonAutomationPeer(layers)).Toggle();
            Settle();
            Check(saved.LayersFolded && !Of("LayerRows").IsVisible && layers.IsVisible, "list heads: the layers fold too");
            window.Close();
            window = Open();
            Settle();
            screens = Part<ToggleButton>("ScreensHead");
            layers = Part<ToggleButton>("LayersHead");
            rows = Of("ScreenRows");
            Check(!rows.IsVisible && !Of("LayerRows").IsVisible && screens.IsChecked == false && (string)screens.Content == "Home", "list heads: folded lists stay so in the next window");
            Click(screens);
            Click(layers);
            Check(rows.IsVisible && Of("LayerRows").IsVisible && Math.Abs(Top("LayersPanel") - line) < 1 && Math.Abs(Top("LayersHead") - open) < 1 && Of("Split").IsEnabled, $"list heads: open again they stand where they were ({line}, {Top("LayersPanel")})");
            window.Session.AddScreen(false);
            Settle();
            Check(Top("LayersPanel") > line + 20, "list heads: another screen gives its list another row");
            window.Session.Undo();
            saved.ScreensFolded = saved.LayersFolded = true;
            window.ResetBars();
            Settle();
            Check(rows.IsVisible && !saved.LayersFolded && Of("LayerRows").IsVisible, "list heads: the reset of the panels opens them");

            CheckSearchInPlace(window, Settle, Click);
        }
        finally
        {
            window.Close();
            saved.ScreensFolded = saved.LayersFolded = false;
        }
    }

    static void CheckSearchInPlace(EditorWindow window, Action settle, Action<ButtonBase> click)
    {
        T Part<T>(string name) => (T)window.FindName(name);
        bool Shown(string name) => Part<FrameworkElement>(name).IsVisible;
        var session = window.Session;
        var list = Part<ListBox>("LayerSearchList");
        var text = Part<TextBox>("LayerSearchText");
        string Look() => string.Join(", ", list.Items.Cast<FoundItem>().Select(item => (item == list.SelectedItem ? "*" : "") + item.Spoken));
        void Type(string words) { text.Text = words; settle(); }

        session.ShowScreen("home");
        session.Select(null);
        settle();
        click(Part<Button>("LayerSearchButton"));
        Check(window.LayerSearchOpen && Shown("LayerSearchPanel") && !Shown("ScreensPanel") && !Shown("LayersPanel") && !Shown("Split") && Shown("LayerSearchHint") && !Shown("LayerSearchBar") && list.Items.Count == 0,
            "find: takes the place of both lists, empty at first");
        Type("аудио");
        Check(Look() == "Home, 1, *Аудио" && Part<TextBlock>("LayerSearchCount").Text == "Found: 1 · This screen" && !Shown("LayerSearchHint") && session.Selection is null, $"find: a layer of the screen shown ({Look()})");
        Check(window.LayerSearchKey(Key.Enter, ModifierKeys.None) && session.Selection == "open-audio" && window.LayerSearchOpen, "find: Enter chooses it, the search stays");

        Type("o");
        Check(Look() == "Screens, 3, *Home, Audio, Volume" || Look().StartsWith("Screens, 3, *Home, Audio, Volume", StringComparison.Ordinal), $"find: screens of the whole project ({Look()})");
        window.LayerSearchKey(Key.Enter, ModifierKeys.None);
        window.LayerSearchKey(Key.Enter, ModifierKeys.None);
        settle();
        Check(session.ActiveScreen == "audio" && ((FoundItem)list.SelectedItem).Row.Screen == "audio", $"find: the second Enter goes on ({Look()})");
        window.LayerSearchKey(Key.Enter, ModifierKeys.Shift);
        Check(session.ActiveScreen == "home", "find: Shift+Enter goes back");

        Type("закрыть");
        Check(list.Items.Count == 0 && Part<TextBlock>("LayerSearchCount").Text == "Found: 0 · This screen" && !Part<Button>("LayerSearchNext").IsEnabled, "find: not on this screen");
        var scope = window.LayerSearchScopeMenu();
        ((MenuItem)scope.Items[1]!).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        settle();
        Check(Look() == "Volume, 1, *Закрыть" && ((MenuItem)scope.Items[0]!).IsChecked && ((MenuItem)window.LayerSearchScopeMenu().Items[1]!).IsChecked, $"find: every screen from the menu ({Look()})");
        window.View = new(1, 5000, 5000);
        window.PickFound(((FoundItem)list.Items[1]!).Row);
        settle();
        Check(session.ActiveScreen == "volume" && session.Selection == "close-volume" && window.LayerSearchOpen && window.View.X < 2000, $"find: a click shows the layer, brings it up and leaves the search open ({window.View.X})");
        window.PickFound(((FoundItem)list.Items[0]!).Row);
        settle();
        Check(Look() == "Volume, 1", "find: a click on a group folds it");
        window.PickFound(((FoundItem)list.Items[0]!).Row);

        var options = window.LayerSearchOptionsMenu();
        Check(options.Items.OfType<MenuItem>().Count() == ControlCatalog.All.Count + 3 && options.Items.OfType<MenuItem>().Any(item => (string)item.Header == Loc.T("Kind.button") + " · 1"),
            $"find: the menu counts the kinds ({string.Join(", ", options.Items.OfType<MenuItem>().Select(item => item.Header))})");
        options.Items.OfType<MenuItem>().Last().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Check(window.LayerSearch.WholeWords && window.LayerSearch.Total == 1, "find: whole words from the menu");

        Check(window.LayerSearchKey(Key.Escape, ModifierKeys.None) && !window.LayerSearchOpen && Shown("ScreensPanel") && Shown("LayersPanel") && Shown("Split") && session.Selection == "close-volume",
            "find: Esc brings the lists back and leaves what was found selected");
        // Ctrl+F: from the panel hidden too
        window.CommandOf("LayersBar").Run();
        settle();
        bool away = !Shown("ScreensPanel");
        Check(window.EditKey(Key.F, ModifierKeys.Control) && window.LayerSearchOpen, "find: Ctrl+F");
        settle();
        Check(away && Shown("LayerSearchPanel") && text.Text == "" && !window.LayerSearch.WholeWords && window.LayerSearch.AllScreens, $"find: brings the panel back, starts anew and keeps where to look ({away}, {Shown("LayerSearchPanel")}, '{text.Text}', {window.LayerSearch.WholeWords}, {window.LayerSearch.AllScreens})");
        session.StartTry();
        settle();
        Check(!window.CommandOf("FindLayers").Can && !Part<Button>("LayerSearchButton").IsEnabled, "find: not in Try");
        session.StopTry();
        window.ShowLayerSearch(false);
        window.NewCanvas();
        settle();
        Check(!window.CommandOf("FindLayers").Can && !Part<Button>("LayerSearchButton").IsEnabled && !window.LayerSearchOpen, "find: nothing to look in before a panel is chosen");
    }
}
