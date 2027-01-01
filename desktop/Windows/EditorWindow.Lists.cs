using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Editor.Canvas;
using Editor.Core.Model;
using Editor.Core.Panels;

namespace Editor.Windows;

// A line of the search in the left panel, as the list shows it
public sealed class FoundItem(FoundRow row, Geometry icon, string? title)
{
    public FoundRow Row => row;
    public Geometry Icon => icon;
    public bool Head => row.Head;
    public int Count => row.Count;
    public IReadOnlyList<FoundPart> Name { get; } = title is null ? row.Name : [new(title, false)];
    public IReadOnlyList<FoundPart> Note => row.Note;
    public Visibility NoteShown => row.Note.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    public string Spoken => string.Join(", ", new[] { title ?? row.Text, string.Concat(row.Note.Select(part => part.Text)), row.Head ? row.Count.ToString() : "" }.Where(part => part != ""));
    public override string ToString() => Spoken;
}

// The words of a found line: the part that was looked for is heavier
public static class FoundLine
{
    public static readonly DependencyProperty PartsProperty = DependencyProperty.RegisterAttached("Parts", typeof(IReadOnlyList<FoundPart>), typeof(FoundLine),
        new PropertyMetadata(null, (of, e) =>
        {
            var inlines = ((TextBlock)of).Inlines;
            inlines.Clear();
            foreach (var part in (IReadOnlyList<FoundPart>?)e.NewValue ?? [])
            {
                var run = new Run(part.Text);
                if (part.Match) run.FontWeight = FontWeights.Bold;
                inlines.Add(run);
            }
        }));
    public static IReadOnlyList<FoundPart>? GetParts(DependencyObject of) => (IReadOnlyList<FoundPart>?)of.GetValue(PartsProperty);
    public static void SetParts(DependencyObject of, IReadOnlyList<FoundPart>? parts) => of.SetValue(PartsProperty, parts);
}

// The two lists of the left panel (05-122), as Figma's: each folds to its head, the folded screens are named by the one
// shown, and the search takes the place of both. What is found and in which order is LayerSearch's.
public partial class EditorWindow
{
    private static readonly Geometry FoldedArrow = Geometry.Parse("M6,4 L10,8 L6,12");
    private LayerSearch layerSearch = null!;

    private void SetupLists()
    {
        ScreenRows.SizeChanged += (_, _) => SizeLists();
        ScreensHeadRow.SizeChanged += (_, _) => SizeLists();
        LayersHead.SizeChanged += (_, _) => SizeLists();
        LayerRows.IsVisibleChanged += (_, _) => { if (session is not null) SeePickedRow(); };
        LabelLists();
        ShowListHeads();
    }

    // The language or the keys changed
    private void LabelLists()
    {
        Tip.Set(LayerSearchButton, commands["FindLayers"]);
        LayerSearchList.Tag = null;
    }

    // ---------- Folding ----------

    // The state and not the click: a screen reader turns the head without one
    private void ListHeadToggled(object sender, RoutedEventArgs e)
    {
        bool folded = ((ToggleButton)sender).IsChecked != true;
        if (folded == (sender == ScreensHead ? settings.ScreensFolded : settings.LayersFolded)) return;  // set from the settings
        if (sender == ScreensHead) settings.ScreensFolded = folded;
        else settings.LayersFolded = folded;
        settings.Save();
        ShowListHeads();
        // After the mouse the keys are the canvas's again; whoever came by Tab stays
        if (InputManager.Current.MostRecentInputDevice is not KeyboardDevice) Surface.Focus();
    }

    private void ShowListHeads()
    {
        string screen = layerList?.Title ?? "", head = Loc.T("ScreensHead");
        bool named = settings.ScreensFolded && screen != "";
        ScreensHead.IsChecked = !settings.ScreensFolded;
        ScreensHead.Content = named ? screen : head;
        ScreensHead.ToolTip = named ? screen : null;
        AutomationProperties.SetName(ScreensHead, named ? $"{head}: {screen}" : head);
        ScreensScroll.Visibility = settings.ScreensFolded ? Visibility.Collapsed : Visibility.Visible;
        LayersHead.IsChecked = !settings.LayersFolded;
        LayersBody.Visibility = settings.LayersFolded ? Visibility.Collapsed : Visibility.Visible;
        Split.IsEnabled = !settings.ScreensFolded && !settings.LayersFolded;
        SizeLists();
    }

    // The screens take no more than their rows need, the layers get the rest. A longer list keeps the share the line gives it.
    private void SizeLists()
    {
        static double Tall(FrameworkElement one) => one.ActualHeight + one.Margin.Top + one.Margin.Bottom;
        const double least = 80;
        double screens = ScreensPanel.Margin.Top + ScreensPanel.Margin.Bottom + Tall(ScreensHeadRow);
        if (!settings.ScreensFolded) screens += ScreenRows.DesiredSize.Height + 1;  // 1: no scrollbar for a rounded pixel
        ScreensRow.MinHeight = Math.Min(least, screens);
        ScreensRow.MaxHeight = screens;
        double layers = LayersPanel.Margin.Top + LayersPanel.Margin.Bottom + Tall(LayersHead);
        LayersRow.MinHeight = settings.LayersFolded ? layers : least;
        LayersRow.MaxHeight = settings.LayersFolded ? layers : double.PositiveInfinity;
    }

    // ---------- The search ----------

    public bool LayerSearchOpen => LayerSearchPanel.Visibility == Visibility.Visible;
    public LayerSearch LayerSearch => layerSearch;  // for the tests

    // Another project: its own search
    private void SearchIn(Editor.Core.Editing.EditorSession session)
    {
        if (LayerSearchOpen) ShowLayerSearch(false);
        layerSearch = new(session) { AllScreens = layerSearch?.AllScreens ?? false };
    }

    public void ShowLayerSearch(bool show)
    {
        if (show)
        {
            Surface.Focus();  // applies a field still being typed into
            fields.Finish();
            ShowCanvasOnly(false);
            SeeSide(LeftPanel, true);
        }
        else if (!LayerSearchOpen) return;
        LayerSearchPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        ScreensPanel.Visibility = Split.Visibility = LayersPanel.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        if (!show)
        {
            LayerSearchText.Text = "";
            layerSearch = new(session) { AllScreens = layerSearch.AllScreens };
            LayerSearchList.ItemsSource = null;
            LayerSearchList.Tag = null;
            Surface.Focus();
            return;
        }
        ShowFoundLayers();
        UpdateLayout();
        if (GetWindow(LayerSearchText) is { } own && own != this) own.Activate();  // the panel in its own window
        LayerSearchText.Focus();
        LayerSearchText.SelectAll();
    }

    private void ShowFoundLayers(bool follow = false)
    {
        if (!LayerSearchOpen) return;
        var rows = layerSearch.Rows();
        if (!ReferenceEquals(LayerSearchList.Tag, rows))
        {
            LayerSearchList.Tag = rows;
            LayerSearchList.ItemsSource = rows.Select(row => new FoundItem(row, IconOf(row), row.Group == LayerSearch.ScreensGroup && row.Head ? Loc.T("ScreensHead") : null)).ToList();
        }
        bool asked = layerSearch.Text.Trim() != "";
        LayerSearchHint.Visibility = LayerSearchText.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        LayerSearchBar.Visibility = asked ? Visibility.Visible : Visibility.Collapsed;
        LayerSearchCount.Text = Loc.Format("FoundCount", layerSearch.Total, Loc.T(layerSearch.AllScreens ? "AllScreens" : "ThisScreen"));
        LayerSearchNext.IsEnabled = LayerSearchPrevious.IsEnabled = layerSearch.Total > 0;
        if (layerSearch.Narrowed) LayerSearchOptions.Themed(ForegroundProperty, "AccentText"); else LayerSearchOptions.ClearValue(ForegroundProperty);
        var current = layerSearch.Current;
        LayerSearchList.SelectedItem = ((IReadOnlyList<FoundItem>)LayerSearchList.ItemsSource).FirstOrDefault(item => ReferenceEquals(item.Row, current));
        if (follow && LayerSearchList.SelectedItem is { } shown) LayerSearchList.ScrollIntoView(shown);
    }

    private Geometry IconOf(FoundRow row) => row.Head ? row.Open ? Glyph("IconChevron") : FoldedArrow : row.Layer is null ? ScreenIcon(row.Kind) : KindIcon(row.Kind);

    private void LayerSearchClick(object sender, RoutedEventArgs e) => commands["FindLayers"].Run();
    private void LayerSearchCloseClick(object sender, RoutedEventArgs e) => ShowLayerSearch(false);
    private void LayerSearchNextClick(object sender, RoutedEventArgs e) => StepFound(1);
    private void LayerSearchPreviousClick(object sender, RoutedEventArgs e) => StepFound(-1);

    private void LayerSearchTyped(object sender, TextChangedEventArgs e)
    {
        if (!LayerSearchOpen) return;
        layerSearch.Text = LayerSearchText.Text;
        ShowFoundLayers(follow: true);
    }

    private void LayerSearchKeyDown(object sender, KeyEventArgs e) => e.Handled = LayerSearchKey(e.Key, Keyboard.Modifiers);

    // Public for the tests, which have no keyboard. False: the key goes to the text.
    public bool LayerSearchKey(Key key, ModifierKeys modifiers)
    {
        switch (key, modifiers)
        {
            case (Key.Escape, ModifierKeys.None): ShowLayerSearch(false); return true;
            case (Key.Enter or Key.Down, ModifierKeys.None): StepFound(1); return true;
            case (Key.Enter, ModifierKeys.Shift) or (Key.Up, ModifierKeys.None): StepFound(-1); return true;
            default: return false;
        }
    }

    // The keyboard stays in the field, so the next Enter goes on
    private void StepFound(int by)
    {
        if (!layerSearch.Step(by)) return;
        Reveal();
        ShowFoundLayers(follow: true);
    }

    private void FoundRowClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: FoundItem item }) PickFound(item.Row);
    }

    // A click on a line. Public for the tests.
    public void PickFound(FoundRow row)
    {
        if (row.Head)
        {
            layerSearch.Fold(row.Group);
            ShowFoundLayers();
            return;
        }
        layerSearch.Show(row);
        Reveal();
        ShowFoundLayers();
        Surface.Focus();  // the arrows and Delete are the found layer's
    }

    // The view stays while the layer is seen whole and large enough to be recognized; otherwise its screen is brought up
    private void Reveal()
    {
        if (session.Trying || session.Blank || Surface.ActualWidth <= 0) return;
        if (session.Selection is { } key && session.Layer(key) is not null)
        {
            var page = SceneLayout.Place(session).First(p => p.Screen.Key == session.ActiveScreen);
            var rect = session.RectOf(key);
            var inset = Covered();
            double left = camera.X + (page.X + rect.X) * camera.Scale, top = camera.Y + (page.Y + rect.Y) * camera.Scale;
            double width = rect.Width * camera.Scale, height = rect.Height * camera.Scale;
            const double small = 12;
            if (left >= inset.Left && top >= inset.Top && left + width <= Surface.ActualWidth - inset.Right && top + height <= Surface.ActualHeight - inset.Bottom &&
                Math.Max(width, height) >= small) return;
        }
        FocusScreen();
    }

    private void LayerSearchScopeClick(object sender, RoutedEventArgs e) => LayerSearchScopeMenu().IsOpen = true;
    private void LayerSearchOptionsClick(object sender, RoutedEventArgs e) => LayerSearchOptionsMenu().IsOpen = true;

    // Public for the tests
    public ContextMenu LayerSearchScopeMenu()
    {
        var menu = Menu(LayerSearchScope);
        Choice(menu, Loc.T("ThisScreen"), !layerSearch.AllScreens, () => layerSearch.AllScreens = false);
        Choice(menu, Loc.T("AllScreens"), layerSearch.AllScreens, () => layerSearch.AllScreens = true);
        return menu;
    }

    public ContextMenu LayerSearchOptionsMenu()
    {
        var menu = Menu(LayerSearchOptions);
        var kinds = layerSearch.Kinds;
        Choice(menu, Loc.T("EveryKind"), layerSearch.Kind is null, () => layerSearch.Kind = null);
        foreach (string kind in ControlCatalog.All.Select(one => one.Key))
        {
            int count = kinds.FirstOrDefault(one => one.Kind == kind).Count;
            Choice(menu, Loc.T("Kind." + kind) + (count > 0 ? $" · {count}" : ""), layerSearch.Kind == kind, () => layerSearch.Kind = kind);
        }
        menu.Items.Add(new Separator { Style = (Style)FindResource("MenuLine") });
        Choice(menu, Loc.T("MatchCase"), layerSearch.MatchCase, () => layerSearch.MatchCase = !layerSearch.MatchCase);
        Choice(menu, Loc.T("WholeWords"), layerSearch.WholeWords, () => layerSearch.WholeWords = !layerSearch.WholeWords);
        return menu;
    }

    private void Choice(ContextMenu menu, string name, bool chosen, Action choose)
    {
        Item(menu, name, () => { choose(); ShowFoundLayers(follow: true); LayerSearchText.Focus(); });
        ((MenuItem)menu.Items[^1]!).IsChecked = chosen;
    }
}
