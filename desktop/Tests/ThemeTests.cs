using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;
using SkiaSharp;
using Palette = Editor.Canvas.Palette;

// 05-049: the light theme beside the dark one. It changes the editor's colours and nothing else.
internal static partial class Program
{
    // 05-066: a frame on the light canvas is one line that reads on a dark button and on a white page, without a white edge
    static void CheckLightFrames(Func<Color, Color, double> contrast)
    {
        var session = new EditorSession(Document.Read(ReadHome()));
        var mute = session.Screens[0].Layers.Single(layer => layer.Key == "mute").Rect;
        // Half a pixel aside, so that the line covers one column of pixels whole
        var camera = new Camera(1, 0.5, 0);
        // Across the left side of Mute, away from the points on its corners
        SKColor[] Across(string? hover = null, ICanvasTool? tool = null)
        {
            using var bitmap = new SKBitmap(1280, 800);
            using (var canvas = new SKCanvas(bitmap)) CanvasRenderer.Draw(canvas, session, camera, tool, hover, false, null);
            return [.. Enumerable.Range((int)mute.X - 6, 13).Select(x => bitmap.GetPixel(x, (int)(mute.Y + mute.Height / 2)))];
        }
        static Color Wpf(SKColor c) => Color.FromRgb(c.Red, c.Green, c.Blue);
        Palette.Use(CanvasColors.Light);
        try
        {
            var plain = Across();
            var hover = Across("mute");
            var (left, top) = (mute.X - 5, mute.Y - 5);
            using var marquee = new MarqueeTool(session, camera, left, top, false);
            marquee.Update(camera, mute.Right + 5, mute.Bottom + 5);
            Check(marquee.Keys.SequenceEqual(["mute"]), "theme: the marquee takes Mute");
            var caught = Across(tool: marquee);
            session.Select("mute");
            var one = Across();
            session.SelectMany(["mute", "volume"]);
            var group = Across();
            foreach (var (name, row) in new[] { ("hover", hover), ("marquee", caught), ("selection", one), ("group", group) })
            {
                Check(!row.SequenceEqual(plain), $"theme: the light {name} frame is drawn");
                Check(row.All(pixel => pixel.Red < 0x60), $"theme: the light {name} frame has no white edge: {string.Join(" ", row)}");
            }
            // At each scale of Windows the line covers whole pixels in its own colour; hover stays thinner than the selection
            foreach (float scale in new[] { 1, 1.25f, 1.35f, 1.5f, 2 })
            {
                int Solid(float width)
                {
                    using var bitmap = new SKBitmap(100, 100);
                    using (var canvas = new SKCanvas(bitmap)) { canvas.Scale(scale); CanvasRenderer.Outline(canvas, new SKRect(10.3f, 10.3f, 80, 80), width); }
                    var row = Enumerable.Range(0, 30).Select(x => bitmap.GetPixel(x, 50)).Where(pixel => pixel.Alpha > 0).ToList();
                    return row.All(pixel => Near(pixel, "#4C8DFF") && pixel.Alpha > 250) ? row.Count : 0;
                }
                int thin = Solid(CanvasRenderer.ThinLine), thick = Solid(CanvasRenderer.FrameLine), key = Solid(CanvasRenderer.KeyLine);
                Check(thin > 0 && thick > thin && key > thick, $"theme: at {scale:0.##} the frames are sharp, hover {thin} px, selection {thick} px, key object {key} px");
            }
            var line = Wpf(one[6]);
            double button = contrast(line, Color.FromRgb(0x28, 0x42, 0x66)), page = contrast(line, Colors.White);
            Check(button >= 3 && page >= 3, $"theme: the light frame reads at 3:1 on a dark button and a white page: {button:0.00}, {page:0.00}");
        }
        finally { Palette.Use(CanvasColors.Dark); }
    }

    static void CheckThemes(string dir)
    {
        // The setting
        string file = Path.Combine(dir, "theme.json");
        Check(new AppSettings().Theme == "dark", "theme: dark until another one is chosen");
        File.WriteAllText(file, "{\"Language\":\"ru\"}");
        Check(AppSettings.Load(file).Theme == "dark", "theme: settings of an earlier version stay dark");
        File.WriteAllText(file, "{\"Theme\":\"neon\"}");
        Check(AppSettings.Load(file).Theme == "dark", "theme: an unknown one falls back to dark");
        File.WriteAllText(file, "{\"Theme\":null}");
        Check(AppSettings.Load(file).Theme == "dark", "theme: so does none");
        new AppSettings { Theme = "light" }.Save(file);
        Check(AppSettings.Load(file).Theme == "light", "theme: the choice survives a restart");

        // The dictionaries
        static Dictionary<string, object> Read(string name)
        {
            var all = new ResourceDictionary { Source = new Uri($"/{typeof(Theme).Assembly.GetName().Name};component/Themes/{name}.xaml", UriKind.Relative) };
            return all.Keys.Cast<string>().ToDictionary(key => key, key => all[key]);
        }
        Dictionary<string, object> dark = Read("Dark"), light = Read("Light");
        Check(dark.Keys.Order().SequenceEqual(light.Keys.Order()), "theme: both have the same colours to give");
        Color Light(string key) => ((SolidColorBrush)light[key]).Color;
        static double Luminance(Color c)
        {
            static double Part(byte value) => value / 255.0 is var v && v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            return 0.2126 * Part(c.R) + 0.7152 * Part(c.G) + 0.0722 * Part(c.B);
        }
        static double Contrast(Color a, Color b) => (Math.Max(Luminance(a), Luminance(b)) + 0.05) / (Math.Min(Luminance(a), Luminance(b)) + 0.05);
        var weak = (from ink in new[] { "Text", "Soft", "Dim", "Faint" } from under in new[] { "Backdrop", "Panel", "Panel2", "Panel3" }
                    where Contrast(Light(ink), Light(under)) < 4.5 select $"{ink} on {under}")
            .Concat(from ink in light.Keys where ink.StartsWith("Code", StringComparison.Ordinal) && ink != "CodeFill" && Contrast(Light(ink), Light("CodeFill")) < 4.5 select ink)
            .Concat(from ink in new[] { "Accent", "Problem", "Caution", "SwitchOff" } where Contrast(Light(ink), Light("Panel")) < 3 select ink)
            .Concat(Contrast(Light("OnAccent"), Light("Accent")) < 4.5 ? ["OnAccent"] : []).ToList();
        Check(weak.Count == 0, $"theme: light text reads at 4.5:1, signs at 3:1 ({string.Join(", ", weak)})");
        CheckLightFrames(Contrast);

        var saved = AppSettings.Current;
        saved.Panels.Clear();
        saved.Toolbar = null;
        saved.ControlBar.Clear();
        saved.Language = "en";
        string audio = Path.Combine(dir, "Theme.studio.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json"), audio);
        var window = new EditorWindow(audio) { ShowActivated = false, ShowInTaskbar = false, Width = 1440, Height = 900 };
        window.Show();
        void Settle() { window.UpdateLayout(); window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); }
        T Part<T>(string name) => (T)window.FindName(name);
        var w = window.Session;
        void Choose(string name)
        {
            Part<Button>("SettingsButton").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Part<RadioButton>(name).IsChecked = true;
            window.ShowSettings(false);
            Settle();
        }
        try
        {
            // The project's picture, the sliders without their own colour
            var json = System.Text.Json.Nodes.JsonNode.Parse(Document.Read(ReadHome()).Serialize())!;
            void Bare(System.Text.Json.Nodes.JsonNode? node)
            {
                if (node is System.Text.Json.Nodes.JsonObject data)
                {
                    if (data["kind"]?.ToString() == "slider") data.Remove("fillColor");
                    foreach (var item in data.ToList()) Bare(item.Value);
                }
                else if (node is System.Text.Json.Nodes.JsonArray list) foreach (var item in list) Bare(item);
            }
            Bare(json);
            Check(!json.ToJsonString().Contains("49A6D8"), "theme: the slider of the picture has no colour of its own");
            byte[] Picture()
            {
                var session = new EditorSession(Document.Read(json.ToJsonString()));  // read anew: a screen keeps its picture
                using var bitmap = new SKBitmap(session.Size.Width, session.Size.Height * session.Screens.Count);
                using var canvas = new SKCanvas(bitmap);
                foreach (var screen in session.Screens) { CanvasRenderer.DrawScreen(canvas, session, screen, session.Size); canvas.Translate(0, session.Size.Height); }
                return bitmap.Bytes;
            }
            SKColor Field() { using var bitmap = new SKBitmap(1440, 900); using var canvas = new SKCanvas(bitmap); window.Paint(canvas); return bitmap.GetPixel(700, 3); }
            byte[] before = Picture();
            Check(Near(Field(), "#131416"), "theme: the field is dark at first");

            // A switch in Logic with a layer selected, in the middle of the work
            string document = w.Document.Serialize();
            w.SetMode(EditorMode.Logic);
            w.Select("open-audio");
            window.View = new Camera(0.4, 320, 200);
            Settle();
            var view = window.View;
            Choose("ThemeLight");
            Check(Theme.IsLight && AppSettings.Load(AppSettings.DefaultPath).Theme == "light" && Near(Field(), "#F7F7F9"), "theme: Settings turns the window and the canvas light at once, and it is kept");
            Check(w.Mode == EditorMode.Logic && w.Selection == "open-audio" && window.View == view && !w.CanUndo && !window.Modified && w.Document.Serialize() == document,
                "theme: the mode, the selection, the view and the project stay, there is nothing to undo");
            Check(Picture().SequenceEqual(before), "theme: the project's screens look the same");

            // Nothing keeps a dark colour: what is on the window, its menus and lists, in each mode
            var old = dark.Where(item => item.Value is SolidColorBrush).Select(item => ((SolidColorBrush)item.Value).Color)
                .Except(light.Values.OfType<SolidColorBrush>().Select(brush => brush.Color)).ToHashSet();
            string Dark(DependencyObject root)
            {
                var found = new List<string>();
                void Look(DependencyObject at)
                {
                    // A swatch shows a colour of the project
                    if (at is Border { Style: { } style } && style == window.FindResource("SwatchBox")) return;
                    foreach (var property in new[] { Panel.BackgroundProperty, Border.BorderBrushProperty, TextElement.ForegroundProperty,
                        System.Windows.Shapes.Shape.StrokeProperty, System.Windows.Shapes.Shape.FillProperty, TextBoxBase.CaretBrushProperty })
                        if (at.GetValue(property) is SolidColorBrush brush && old.Contains(brush.Color))
                            found.Add($"{at.GetType().Name} {(at as FrameworkElement)?.Name} {property.Name} {brush.Color}");
                    for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++) Look(VisualTreeHelper.GetChild(at, i));
                }
                Look(root);
                return string.Join("; ", found.Distinct().Take(5));
            }
            void Clean(string what) { Settle(); string left = Dark(window); Check(left == "", $"theme: no dark colour is left in {what}{(left == "" ? "" : ": " + left)}"); }
            Clean("Logic");
            w.SetMode(EditorMode.Design);
            Clean("Design");
            foreach (string group in new[] { "Customize", "Sections" })
            {
                if (group == "Customize") window.Customize(true); else window.CustomizeSections(true);
                Clean(group);
                if (group == "Customize") window.Customize(false); else window.CustomizeSections(false);
            }
            foreach (var (name, menu) in new[] { ("a panel", window.SideMenu("LeftPanel")), ("the problems", window.ProblemMenu()), ("the panels", window.PanelsMenu()) })
            {
                menu.IsOpen = true;
                Settle();
                string left = Dark(menu);
                Check(left == "" && ((SolidColorBrush)menu.Background).Color == Light("Panel2"), $"theme: the menu of {name} is light {left}");
                menu.IsOpen = false;
            }
            window.ShowAbout(true);
            Clean("About");
            window.ShowAbout(false);
            var notes = ReleaseNotes.All;
            ReleaseNotes.All = ReleaseNotes.Read(NotesSample);
            window.ShowWhatsNew(true);
            Clean("What's new");
            window.ShowWhatsNew(false);
            ReleaseNotes.All = notes;
            string dialogLeft = "none";
            window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
            {
                var dialog = Application.Current.Windows.OfType<Dialog>().Single();
                dialogLeft = Dark(dialog);
                dialog.Close();
            });
            Dialog.Ask(window, "Title", "Text", "Do", "Other", "Cancel");
            Check(dialogLeft == "", $"theme: a dialog is light {dialogLeft}");

            // What is typed and not yet applied stays in its field, and Try goes on
            w.Select("open-audio");
            Settle();
            var box = Fields(window).First(field => Equals(field.Tag, "W") && field.IsVisible);
            string width = box.Text;
            box.Text = "77";
            Theme.Apply("dark");
            Settle();
            Check(box.Text == "77" && Near(Field(), "#131416"), "theme: a value being typed stays through a switch");
            box.Text = width;
            w.StartTry();
            w.TryPress(150, 250);
            w.TryRelease();
            string? page = w.TryPage;
            Theme.Apply("light");
            Clean("Try");
            Check(w.Trying && w.TryPage == page && page == "audio", "theme: Try stays on its page");
            w.StopTry();
            Choose("ThemeDark");
            Check(!Theme.IsLight && Near(Field(), "#131416") && ((SolidColorBrush)window.Background).Color == ((SolidColorBrush)dark["Backdrop"]).Color &&
                w.Document.Serialize() == document, "theme: and back to dark, the project untouched");
        }
        finally
        {
            window.Close();
            saved.Theme = Theme.Default;
            saved.Save();
            Theme.Apply(Theme.Default);
        }

        static IEnumerable<TextBox> Fields(DependencyObject at) => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(at)).Select(i => VisualTreeHelper.GetChild(at, i))
            .SelectMany(child => Fields(child).Concat(child is TextBox box ? [box] : []));
    }
}
