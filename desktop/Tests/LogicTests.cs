using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;
using SkiaSharp;

// 05-084: several buttons, an arrow's line and an arrow let go in the empty
internal static partial class Program
{
    static void CheckLogicCanvas(StudioDocument audio)
    {
        // Home gets two buttons more, one locked and one hidden among them
        var built = audio.AddLayer("home", "button", new(120, 400, 140, 60)).Document.AddLayer("home", "button", new(120, 500, 140, 60)).Document
            .AddLayer("home", "button", new(120, 600, 140, 60)).Document.AddLayer("home", "label", new(300, 400, 140, 60)).Document;
        built = built.LockLayers(["button-1"], true).HideLayers(["button-3"], true);
        string file = Path.Combine(Path.GetTempPath(), $"StudioLogic-{Guid.NewGuid():N}.studio.json");
        File.WriteAllText(file, built.Serialize());
        var view = new Camera(.25, 40, 120);
        int step = built.Size.Width + SceneLayout.Gap;
        Point On(int screen, double x, double y) { var p = view.ToView(screen * step + x, y); return new(p.X, p.Y); }
        const ModifierKeys none = ModifierKeys.None, shift = ModifierKeys.Shift, ctrl = ModifierKeys.Control;
        var window = new EditorWindow(file) { View = view };
        try
        {
            var session = window.Session;
            session.SetMode(EditorMode.Logic);
            string before = session.Document.Serialize();
            void Click(Point at, ModifierKeys keys = none) { window.Press(at, keys); window.Release(); }
            void Drag(Point from, Point to, ModifierKeys keys = none) { window.Press(from, keys); window.DragTo(to, keys); window.Release(); }

            Drag(On(0, 60, 180), On(0, 480, 700));
            Check(session.Selected.SequenceEqual(["open-audio", "button-1", "button-2"]), "a frame in Logic takes the buttons, the locked one too, not the label and not the hidden one");
            Click(On(0, 180, 530), shift);
            Check(session.Selected.SequenceEqual(["open-audio", "button-1"]), "Shift+click takes a button out");
            Click(On(0, 180, 530), shift);
            Check(session.Selection == "button-2" && session.Selected.Count == 3, "and brings it back");
            window.ToolKey(Key.L, down: true);
            Drag(On(0, 180, 530), On(2, 640, 700));
            Check(session.Selected.Count == 3 && session.LinksFrom("button-1") is [{ Target: "volume" }] && session.LinksFrom("button-2") is [{ Target: "volume" }] && session.LinksFrom("open-audio").Count == 2 &&
                window.InspectorPanel.BehaviorLines.Count == 4 && window.InspectorPanel.BehaviorLines[0].Text.Contains("Audio"), "an arrow from one of three selected buttons starts at all three, the card lists them");
            Check(session.Undo() && !session.CanUndo && session.Document.Serialize() == before, "one undo step");
            session.Select(null);
            Drag(On(0, 180, 530), On(2, 640, 700));
            Check(session.Selected.SequenceEqual(["button-2"]) && session.Document.Behavior!.Links.Count == 4 && session.Undo(), "from a button outside the selection it starts at that one alone");

            // Let go between the screens
            Drag(On(0, 180, 530), On(0, built.Size.Width + 120, 900));
            var menu = window.LinkMenu!;
            var items = menu.Items.OfType<MenuItem>().ToList();
            Check(!session.CanUndo && items.Select(item => (string)item.Header).SequenceEqual([Loc.T("NewPage"), Loc.T("NewPopup"), $"Home · {Loc.T("Screen.Page")}", $"Audio · {Loc.T("Screen.Page")}", $"Volume · {Loc.T("Screen.Popup")}"]),
                "an arrow let go in the empty asks where it leads");
            items[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(session.Screens.Count == 4 && session.LinksFrom("button-2") is [{ Action: StudioAction.ShowPopup }] && window.ActiveTool == "Link" && session.Undo() && !session.CanUndo, "New popup: made and linked in one undo step");
            items[3].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(session.LinksFrom("button-2") is [{ Action: StudioAction.Navigate, Target: "audio" }] && session.Undo(), "a screen there is: linked");
            window.Press(On(0, 180, 530), none);
            window.DragTo(On(0, built.Size.Width + 120, 900), none);
            window.EditKey(Key.Escape, none);
            Check(ReferenceEquals(window.LinkMenu, menu) && !session.CanUndo, "Esc asks nothing");
            window.ToolKey(Key.V, down: true);

            // The line of an arrow
            var line = Enumerable.Range(0, 1300 * 200).Select(i => (X: i % 1300, Y: 100 + i / 1300)).First(p => p.X > On(0, built.Size.Width + 60, 0).X && p.X < On(1, -60, 0).X && LinkCurves.LineAt(session, view, p.X, p.Y) == "to-audio" && LinkCurves.EndAt(session, view, p.X, p.Y) is null);
            var on = new Point(line.X + 1, line.Y + 1);
            Check(CanvasInput.Hover(session, view, on.X, on.Y).Link == "to-audio" && session.SelectedLink is null, "the mouse finds an arrow by its line");
            Click(on);
            Check(session.SelectedLink == "to-audio" && session.Selection == "open-audio" && window.CommandOf("DeleteAction") is { Can: true } delete && delete.Text == Loc.T("DeleteLink"), "a click there chooses it");
            var chosen = Shot(session);
            Check(window.EditKey(Key.Delete, none) && session.LinksFrom("open-audio").Count == 0 && session.OwnerOf("open-audio") is not null && session.Undo(), "Delete takes the arrow, not the button");
            session.Select("open-audio");
            Check(!window.CommandOf("DeleteAction").Can && !window.EditKey(Key.Delete, none) && session.Document.Serialize() == before, "Delete on a button in Logic does nothing");
            Check(LinkCurves.LineAt(session, view, On(0, 190, 230).X, On(0, 190, 230).Y) is null, "over a button the button is taken");

            // Copied to others
            Check(window.EditKey(Key.C, ctrl), "Ctrl+C on a button in Logic");
            session.SelectMany(["button-1", "button-2"]);
            Check(!window.CommandOf("CopyLayers").Can && window.EditKey(Key.V, ctrl) && session.LinksFrom("button-1") is [{ Target: "audio" }] && session.LinksFrom("button-2") is [{ Target: "audio" }] &&
                session.Screen("home").Layers.Count == built.Snapshot()["pages"]![0]!["layers"]!.AsArray().Count && session.Undo() && session.Document.Serialize() == before, "Ctrl+V gives its links to the selected buttons, no layer is added");

            // Paler others
            session.Select(null);
            var plain = Shot(session);
            Click(On(2, 640, 750));
            Check(session.ActiveScreen == "volume" && session.LitLinks!.Count == 2 && !session.LitLinks.Contains("to-audio"), "a click on a screen chooses it with its links");
            var paled = Shot(session);
            // The line is within a few pixels of the point; how much blue it adds in all tells its width too
            int Strength(SKColor[] pixels) => Enumerable.Range(-9, 19).Sum(dy => Math.Max(0, pixels[((int)on.Y + dy) * 1300 + (int)on.X].Blue - Palette.Field.Blue));
            Check(Strength(chosen) > Strength(plain) && Strength(plain) > 2 * Strength(paled) && Strength(paled) > 0, "the arrows of the others pale and stay in sight");
            Click(On(0, built.Size.Width + 120, 1500));
            Check(session.LitLinks is null && session.Selection is null, "a click between the screens lets everything go");
            session.Select("button-2");
            window.Press(On(0, built.Size.Width + 120, 1500), none);
            window.DragTo(On(0, built.Size.Width + 200, 1500), none);
            window.Release();
            Check(session.Selection == "button-2" && session.Document.Serialize() == before, "a pan there keeps the selection");

            // The map: a screen is moved by its name
            var name = view.ToView(2 * step + built.Size.Width / 2.0, 0);
            var grab = new Point(name.X, name.Y - 28);
            var below = new Point(grab.X - step * view.Scale + 5, grab.Y + (built.Size.Height + SceneLayout.Gap) * view.Scale);
            Drag(grab, below);
            Check(session.Places["volume"] == new ScreenPlace(step, built.Size.Height + SceneLayout.Gap) && session.ActiveScreen == "volume", "a screen is moved by its name and takes the line of the one above");
            Check(SceneLayout.Hit(session, view, On(1, 640, 0).X, view.ToView(0, built.Size.Height + SceneLayout.Gap + 400).Y)?.Screen.Key == "volume" && session.Undo() && session.Document.Serialize() == before, "it is found there, one undo step");
            window.Press(grab, none);
            window.DragTo(below, none);
            Check(window.EditKey(Key.Escape, none) && session.Document.Serialize() == before, "Esc leaves it in place");
            Click(grab);
            Check(!session.CanRedo || session.Document.Serialize() == before, "a click on a name moves nothing");
            Check(window.CommandOf("ArrangeScreens").Run() && session.Places["volume"].X == step && session.Places["volume"].Y > session.Places["audio"].Y, "Arrange screens by links in the menu");
            session.SetMode(EditorMode.Design);
            window.View = view;
            var there = SceneLayout.Place(session).First(place => place.Screen.Key == "volume");
            var home = SceneLayout.Place(session).First(place => place.Screen.Key == "home");
            Point In(Placed place, double x, double y) { var p = view.ToView(place.X + x, place.Y + y); return new(p.X, p.Y); }
            var button = session.RectOf("open-audio");
            Drag(In(home, button.X + 20, button.Y + 20), In(there, 320, 320));
            Check(session.OwnerOf("open-audio")!.Key == "volume" && session.RectOf("open-audio") is { X: >= 290 and <= 310, Y: >= 290 and <= 310 } && session.Undo(), "Design: a layer dragged to a screen on another line lands under the mouse");
            Check(!window.CommandOf("ArrangeScreens").Can, "Design does not lay the map out");
            window.View = view;
            var fixedName = view.ToView(home.X + built.Size.Width / 2.0, home.Y);
            string laid = session.Document.Serialize();
            Drag(new(fixedName.X, fixedName.Y - 28), new(fixedName.X + 200, fixedName.Y + 100));
            Check(session.Document.Serialize() == laid, "nor moves a screen by its name");

            // Several buttons in Logic have a frame without resize points: nothing is resized there
            session.Select("open-audio");
            session.DuplicateSelection();
            session.SelectMany(["open-audio", session.Selection!]);
            Check(session.SelectionBounds is { } two && SceneLayout.GripAt(session, view, In(home, two.X, two.Y).X, In(home, two.X, two.Y).Y) != Grip.None, "Design: several layers are resized by their frame");
            session.SetMode(EditorMode.Logic);
            Check(session.SelectionBounds is { } same && SceneLayout.GripAt(session, view, In(home, same.X, same.Y).X, In(home, same.X, same.Y).Y) == Grip.None, "Logic: they are not");
            session.SetMode(EditorMode.Design);
            session.Undo();

            // The search knows the project
            window.ShowPalette(true);
            window.SearchCommand("open-audio");
            Check(window.FoundCommands is [{ Keys: "open-audio" } first, ..] && first.Path.EndsWith("Home") && window.PaletteKey(Key.Enter, none) && session.Selection == "open-audio", "search: a layer key leads to its control");
            window.ShowPalette(true);
            window.SearchCommand("volume");
            Check(window.FoundCommands.First(item => item.Command.Id == "Place") is { Text: "Volume" } && window.PaletteKey(Key.Escape, none), "search: a screen by its name comes before its controls");
            window.ShowPalette(true);
            window.SearchCommand("");
            Check(window.FoundCommands.All(item => item.Command.Id != "Place"), "search: with nothing typed only commands stand there");
            window.ShowPalette(false);

            SKColor[] Shot(EditorSession shown)
            {
                using var image = new SKBitmap(1300, 600);
                using var canvas = new SKCanvas(image);
                CanvasRenderer.Draw(canvas, shown, view, null, null, false, null);
                return image.Pixels;
            }
        }
        finally { window.Close(); File.Delete(file); }
    }
}
