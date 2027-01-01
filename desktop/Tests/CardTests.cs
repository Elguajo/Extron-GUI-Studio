using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Editor.Core.Editing;
using Editor.Windows;

// 05-078: the windows over the editor look alike, in every theme and at the smallest editor.
internal static partial class Program
{
    static void CheckCards()
    {
        var saved = AppSettings.Current;
        saved.Panels.Clear();
        var window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false, Width = 960, Height = 600 };
        window.Show();
        var root = (Grid)window.Content;
        int children = root.Children.Count;

        // Asks a question and looks at its window from inside ShowDialog
        void Ask(Action<Dialog> look)
        {
            bool shown = false;
            window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
            {
                var card = Application.Current.Windows.OfType<Dialog>().Single();
                try { shown = true; card.UpdateLayout(); look(card); }
                finally { if (card.IsVisible) card.Close(); }
            });
            Dialog.Ask(window, "Title", "Text", "Do", "Other", "Cancel");
            Check(shown, "cards: the question is shown");
        }
        static IEnumerable<DependencyObject> All(DependencyObject at) => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(at))
            .Select(i => VisualTreeHelper.GetChild(at, i)).SelectMany(child => All(child).Prepend(child));
        // What is painted in a colour that the theme does not have
        static string Foreign(Window card)
        {
            var theme = Application.Current.Resources.MergedDictionaries.SelectMany(all => all.Values.OfType<SolidColorBrush>()).Select(brush => brush.Color).ToHashSet();
            // Only what is drawn: a control hands its brushes to its template, and a border of no thickness has no line
            static IEnumerable<(string What, Brush? Brush)> Drawn(DependencyObject at) => at switch
            {
                Border border => [("Background", border.Background), ("BorderBrush", border.BorderThickness == default ? null : border.BorderBrush)],
                Panel panel => [("Background", panel.Background)],
                Shape shape => [("Fill", shape.Fill), ("Stroke", shape.Stroke)],
                TextBlock text => [("Foreground", text.Foreground)],
                TextBox box => [("Foreground", box.Foreground), ("CaretBrush", box.CaretBrush), ("SelectionBrush", box.SelectionBrush)],
                _ => []
            };
            return string.Join("; ", (from at in All(card).OfType<FrameworkElement>()
                where at.IsVisible && at.ActualWidth > 0 && at.ActualHeight > 0 && at.TemplatedParent is not ProgressBar
                from drawn in Drawn(at)
                where drawn.Brush is SolidColorBrush { Color: { A: > 0 } color } && !theme.Contains(color)
                select $"{at.GetType().Name} {at.Name} {drawn.What} {drawn.Brush}").Distinct().Take(5));
        }
        try
        {
            foreach (string theme in Theme.Names)
            {
                Theme.Apply(theme);
                Ask(card =>
                {
                    string foreign = Foreign(card);
                    Check(foreign == "", $"cards: a question has only the colours of the {theme} theme {foreign}");
                });
            }
            Ask(card =>
            {
                Check(root.Children.Count == children + 1 && card.Owner == window, "cards: the editor is dimmed under a question");
                Check(card.ActualHeight <= window.ActualHeight + 80 && ((FrameworkElement)card.FindName("PrimaryButton")).IsVisible,
                    $"cards: a question is no higher than the smallest editor ({card.ActualHeight - 80:0} of {window.ActualHeight:0})");
                card.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(card)!, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                Check(!card.IsVisible, "cards: Esc closes a question");
            });
            Check(root.Children.Count == children, "cards: and the editor is bright again");
            CheckOneLook(window, All);
        }
        finally
        {
            Theme.Apply(Theme.Default);
            window.Close();
        }
    }

    // The same thing looks the same wherever it stands: the eight differences the owner listed
    static void CheckOneLook(EditorWindow window, Func<DependencyObject, IEnumerable<DependencyObject>> all)
    {
        T Part<T>(string name) where T : class => (T)(window.FindName(name) ?? window.InspectorPanel.FindName(name));
        void Settle() { window.UpdateLayout(); window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); }
        static T Above<T>(DependencyObject at) where T : DependencyObject { while (at is not T) at = VisualTreeHelper.GetParent(at); return (T)at; }

        // What is seen now, in sizes the design system does not have. The window's buttons are glyphs, not text
        var odd = new SortedSet<string>();
        double[] sizes = [12, 13, 15, 18], corners = [6, 7, 8, 10, 11, 12, 18];
        void Measure(string where, DependencyObject at)
        {
            Settle();
            foreach (var part in all(at).OfType<FrameworkElement>().Where(part => part.IsVisible && part.ActualHeight > 0))
            {
                double size = part switch { TextBlock text when text.FontFamily.Source == "Segoe UI" => text.FontSize, TextBox box => box.FontSize, _ => 13 };
                if (!sizes.Contains(size)) odd.Add($"{where}: {part.GetType().Name} {part.Name} {(part as TextBlock)?.Text} is {size}");
                // Under 4 it is a mark or a page's edge
                if (part is Border { CornerRadius.TopLeft: >= 4 and var corner } && !corners.Contains(corner)) odd.Add($"{where}: {part.Name} is rounded by {corner}");
            }
        }

        // In whole points: a scale of 130 % puts the edges on pixels, 31.75 for 32
        // A search: the box, the magnifier, and the hint where the text will start
        var boxes = new List<string>();
        void Search(TextBox box, TextBlock hint)
        {
            Settle();
            var border = Above<Border>(VisualTreeHelper.GetParent(box));
            double text = box.TranslatePoint(box.GetRectFromCharacterIndex(0).TopLeft, border).X, said = hint.TranslatePoint(new Point(), border).X;
            boxes.Add($"{border.ActualHeight:0} {border.CornerRadius.TopLeft} {box.FontSize} {hint.FontSize} {all(border).OfType<Path>().Count(path => path.Data == window.FindResource("IconFind"))} {text:0} {said:0}");
        }

        window.ShowPalette(true); Search(Part<TextBox>("PaletteText"), Part<TextBlock>("PaletteHint")); Measure("search", window); window.ShowPalette(false);
        window.Customize(true); Search(Part<TextBox>("CustomizeSearch"), Part<TextBlock>("CustomizeHint")); Measure("customize", window); window.Customize(false);
        window.OpenKeys(); Search(Part<TextBox>("KeysSearch"), Part<TextBlock>("KeysHint")); Measure("keys", window);
        foreach (string tab in new[] { "AppIconTab", "CanvasTab", "GeneralTab" }) { Part<RadioButton>(tab).IsChecked = true; Measure(tab, window); }
        window.ShowSettings(false);
        window.ShowAbout(true); Measure("about", window); window.ShowAbout(false);
        var notes = ReleaseNotes.All;
        ReleaseNotes.All = ReleaseNotes.Read(NotesSample);
        window.ShowWhatsNew(true); Measure("what's new", window); window.ShowWhatsNew(false);
        ReleaseNotes.All = notes;
        window.CommandOf("SideTabs").Run(); Measure("tabs", window); window.CommandOf("SideTabs").Run();

        var shortcuts = window.ShortcutsWindow();
        shortcuts.ShowActivated = false;
        shortcuts.Show();
        Search((TextBox)shortcuts.FindName("Search"), (TextBlock)shortcuts.FindName("Hint"));
        Measure("shortcuts", shortcuts);

        var cards = new[] { Part<Border>("SettingsWindow"), Part<Border>("AboutCard"), (Border)shortcuts.Content };
        Check(cards.All(card => card.CornerRadius == new CornerRadius(18) && card.Background == window.FindResource("Panel") && card.BorderBrush == window.FindResource("Line2") && card.Effect == window.FindResource("DialogShadow")),
            "one look: Settings, About and the shortcuts are the same card as a question");
        shortcuts.Close();

        Check(new[] { "CustomizeDone", "KeysReplace" }.All(name => Part<Button>(name).Style == window.FindResource("MainChoice")), "one look: the main button is the same in a panel, in Settings and in a question");

        var options = new[] { "DesignMode", "LogicMode", "LangEn", "LangRu", "ThemeDark", "ThemeLight", "HomeAsGrid", "HomeAsList" }.Select(name => Part<RadioButton>(name)).ToList();
        Check(options.All(option => option.Style == window.FindResource("Option") && Above<Border>(VisualTreeHelper.GetParent(option)).Style == window.FindResource("Options")) &&
            ((Style)window.FindResource("SideTab")).BasedOn == window.FindResource("Option"), "one look: a switch of two is the same everywhere");
        // The well is 32 with 24 for an option, to a pixel of the screen. A lower bar or row would cut it, as Home's did
        var wells = new SortedSet<string>();
        void Well(params string[] names)
        {
            Settle();
            foreach (var option in names.Select(name => Part<RadioButton>(name)))
            {
                var well = Above<Border>(VisualTreeHelper.GetParent(option));
                wells.Add($"{(Math.Abs(well.ActualHeight - 32) < 1.1 ? 32 : well.ActualHeight):0.##} {well.CornerRadius.TopLeft} {well.Background == window.FindResource("Well")} {well.BorderBrush == window.FindResource("Line")} {option.ActualHeight:0} {option.FontSize} {LayoutInformation.GetLayoutClip(well) is null}");
            }
        }
        Well("DesignMode", "LogicMode");
        window.ShowSettings(true); Well("LangEn", "LangRu", "ThemeDark", "ThemeLight"); window.ShowSettings(false);

        // The name begins where its kind does; the titles of sections are one size
        var w = window.Session;
        foreach (var mode in new[] { EditorMode.Design, EditorMode.Logic })
        {
            w.SetMode(mode);
            foreach (var layer in w.Screen(w.ActiveScreen).Layers.DistinctBy(layer => layer.Kind)) { w.Select(layer.Key); Measure($"{mode} {layer.Kind}", window); }
        }
        w.SetMode(EditorMode.Design);
        Settle();
        var title = Part<TextBox>("PropsTitle");
        double name = title.TranslatePoint(title.GetRectFromCharacterIndex(0).TopLeft, window).X, kind = Part<TextBlock>("PropsKind").TranslatePoint(new Point(), window).X;
        Check(Math.Abs(name - kind) < 0.6, $"one look: the name in the inspector stands over its kind ({name:0.#}, {kind:0.#})");
        var titles = all(window).OfType<TextBlock>().Where(text => text.IsVisible && text.FontWeight == FontWeights.SemiBold && text.Style is { } style &&
            (style == window.FindResource("H2") || style == window.FindResource("H3"))).ToList();
        Check(titles.Count > 4 && titles.All(text => text.FontSize == 13 && text.Foreground == window.FindResource("Text")), $"one look: {titles.Count} titles of sections are alike");

        // The keyboard: the accent line in one of its three shapes, or drawn by the template itself. Never Windows' dots
        object[] lines = [window.FindResource("FocusLine"), window.FindResource("FocusRow"), window.FindResource("FocusPill")];
        var dotted = new List<string>();
        int seen = 0;
        foreach (var (key, style) in Styles(window.Resources))
        {
            if (!typeof(ButtonBase).IsAssignableFrom(style.TargetType)) continue;
            var control = (ButtonBase)Activator.CreateInstance(style.TargetType)!;
            control.Style = style;
            if (!control.Focusable) continue;
            seen++;
            bool own = control.Template.Triggers.OfType<Trigger>().Any(trigger => trigger.Property == UIElement.IsKeyboardFocusedProperty &&
                trigger.Setters.OfType<Setter>().Any(setter => setter.Value is DynamicResourceExtension { ResourceKey: "Accent" }));
            if (control.FocusVisualStyle is null ? !own : !lines.Contains(control.FocusVisualStyle)) dotted.Add(key);
        }
        Check(seen > 10 && dotted.Count == 0, $"one look: {seen} kinds of buttons show the keyboard with the accent line {string.Join(", ", dotted)}");

        // Home is the last: the editor is behind it from here on
        window.ShowWelcome();
        Search(Part<TextBox>("HomeSearch"), Part<TextBlock>("HomeHint"));
        Measure("home", window);
        Well("HomeAsGrid", "HomeAsList");
        Check(wells.SequenceEqual(["32 10 True True 24 12 True"]), $"one look: the switch stands whole in the bar, in Settings and on Home ({string.Join(" | ", wells)})");
        Check(boxes.Count == 5 && boxes.Distinct().Count() == 1 && boxes[0].Split(' ') is ["32", "6", "13", "13", "1", var starts, var hinted] && starts == hinted,
            $"one look: the five searches are one field ({string.Join(" | ", boxes)})");
        Check(odd.Count == 0, $"one look: only the sizes and corners of the design system {string.Join("; ", odd.Take(8))}");

        static IEnumerable<(string Key, Style Style)> Styles(ResourceDictionary from) => from.Keys.Cast<object>().Where(key => from[key] is Style).Select(key => ($"{key}", (Style)from[key]))
            .Concat(from.MergedDictionaries.SelectMany(Styles));
    }
}
