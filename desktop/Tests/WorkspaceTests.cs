using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Editor.Core.Panels;
using Editor.Windows;

// 05-125: the arrangements of the panels by name, Window › Workspace
internal static partial class Program
{
    static void CheckWorkspaces()
    {
        var saved = AppSettings.Current;
        saved.Panels.Clear();
        (saved.SideTab, saved.Toolbar, saved.Language, saved.Workspaces) = (null, null, "en", new());
        string file = System.IO.Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json");
        var window = new EditorWindow(file) { ShowActivated = false, ShowInTaskbar = false, Width = 1100, Height = 700, WindowStartupLocation = WindowStartupLocation.Manual, Left = 60, Top = 40 };
        window.Show();
        T Part<T>(string name) => (T)window.FindName(name);
        void Settle() { window.UpdateLayout(); window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); }
        Settle();
        Card left = Part<Card>("LeftPanel"), right = Part<Card>("RightPanel"), tools = Part<Card>("ArrangeBar");
        var space = Part<Grid>("Workspace");
        double At(Card card) => card.TranslatePoint(new Point(), space).X;
        bool Apart() => saved.SideTab is null && At(left) == 0 && left.IsVisible && right.IsVisible && Math.Abs(At(right) + right.ActualWidth - space.ActualWidth) < 1;
        MenuItem Sub() => window.PanelsMenu().Items.OfType<MenuItem>().First(item => (string)item.Header == "Workspace");
        string Menu() => string.Join(" ", Sub().Items.Cast<object>().Select(item => item is MenuItem entry ? $"{entry.Header}{(entry.IsChecked ? "+" : "")}{(entry.IsEnabled ? "" : "!")}" : "-"));
        void Choose(string name) { Sub().Items.OfType<MenuItem>().First(item => (string)item.Header == name).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Settle(); }
        string untouched = window.Session.Document.Serialize();

        Check(Menu() == "Essentials+ Compact - New workspace… Rename workspace…! Delete workspace…!", "workspaces: the built-in ones, the usual one is in use");
        Check(Apart(), "workspaces: the panels stand where they always did");

        // What left the menu is still a command: its keys and the search know it
        Check(!window.PanelsMenu().Items.OfType<MenuItem>().Any(item => ((string)item.Header).StartsWith("Detach", StringComparison.Ordinal)) &&
            window.Keymap.Slots.Any(slot => slot.Id == "DetachLayers"), "workspaces: Detach is not in the menu and keeps its keys");
        window.ShowPalette(true);
        window.SearchCommand("detach inspector");
        Check(window.FoundCommands is [{ Text: "Detach inspector", Can: true }], "workspaces: the command search finds it");
        window.PaletteKey(Key.Escape, ModifierKeys.None);

        // Each keeps what was moved in it
        window.WidenSide("LeftPanel", 330);
        window.EndWiden();
        Settle();
        Choose("Compact");
        Check(saved.SideTab == "LeftPanel" && left.IsVisible && !right.IsVisible && At(left) > 500 && Menu().StartsWith("Essentials Compact+", StringComparison.Ordinal), "workspaces: Compact has both panels on the right as tabs");
        window.CommandOf("ArrangeBar").Run();
        Choose("Essentials");
        Check(Apart() && Math.Abs(left.ActualWidth - 330) < 1 && tools.IsVisible, "workspaces: back in the usual one, the panels are as they were left");
        Choose("Compact");
        Check(!tools.IsVisible && saved.SideTab == "LeftPanel", "workspaces: so are they in the other");
        window.EditKey(Key.D0, ModifierKeys.Control | ModifierKeys.Alt);
        Settle();
        Check(tools.IsVisible && saved.SideTab == "LeftPanel" && saved.Workspaces.Current == "Compact", "workspaces: reset gives the places of the one in use");
        Choose("Essentials");

        // The user's own
        window.CommandOf("ControlBar").Run();
        window.DetachSide("RightPanel", true);
        Settle();
        double floats = At(right);
        window.KeepWorkspace(" Room_A ");
        Check(Menu() == "Essentials Compact - Room_A+ - New workspace… Rename workspace… Delete workspace…", "workspaces: a new one stands under the built-in ones and is in use");
        window.DetachSide("RightPanel", false);
        window.ResetBars();
        Settle();
        Check(!right.Flat && At(right) == floats && saved.ControlBarHidden, "workspaces: reset brings it back as it was saved");
        window.ShowPalette(true);
        window.SearchCommand("room_a");
        Check(window.FoundCommands.Any(item => item is { Text: "Room_A", Path: "Window › Workspace" }), "workspaces: the search finds it by name");
        window.PaletteKey(Key.Escape, ModifierKeys.None);
        window.RenameWorkspace("Room B");
        Check(Menu().Contains("- Room B+ -") && saved.Workspaces.Own.Count == 1, "workspaces: renamed, it is the same one");
        window.UseWorkspace("Compact");
        window.KeepWorkspace("room b");
        Check(saved.Workspaces.Own is [{ Name: "room b", Saved.SideTab: "LeftPanel" }] && saved.Workspaces.Current == "room b", "workspaces: saved under a name that is there, it takes its place");
        static bool Refused(Action keep) { try { keep(); return false; } catch (ArgumentException) { return true; } }
        Check(Refused(() => window.KeepWorkspace("essentials")) && Refused(() => window.RenameWorkspace(" ")), "workspaces: a built-in name and an empty one are refused");

        // A panel being filled
        window.CustomizeSections(true);
        window.ResetBars();
        bool kept = window.Customizing;
        Choose("Essentials");
        Check(kept && !window.Customizing, "workspaces: a reset leaves the filling of a panel open, another workspace ends it");
        Choose("room b");

        // The canvas alone
        window.CommandOf("CanvasOnly").Run();
        Choose("room b");
        Check(!window.CommandOf("CanvasOnly").On!() && left.IsVisible, "workspaces: the one in use chosen again brings the panels back");
        window.CommandOf("CanvasOnly").Run();
        Choose("Essentials");
        Check(!window.CommandOf("CanvasOnly").On!() && right.IsVisible, "workspaces: so does another one");

        // A panel in its own window comes and goes with its workspace
        window.ResetBars();
        window.OwnSide("RightPanel");
        Settle();
        window.KeepWorkspace("Two screens");
        Choose("Compact");
        Check(window.SideWindows.Count == 0 && right.Parent == space, "workspaces: the panel's window goes with its workspace");
        Choose("Two screens");
        Check(window.SideWindows.Count == 1 && window.SideWindows[0].IsVisible && right.Parent != space, "workspaces: and comes back with it");
        window.DeleteWorkspace();
        Settle();
        Check(saved.Workspaces.Current == Workspaces.Usual && !saved.Workspaces.Has("Two screens") && !saved.Workspaces.Left.ContainsKey("Two screens"), "workspaces: deleted, the usual one takes its place");

        // The dialogs. Each answer is given by its turn: the text typed, none for a question, and the button. Returns what was said under the field
        List<string> Answer(string command, params (string? Text, string Button)[] answers)
        {
            var said = new List<string>();
            int next = 0;
            var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(20) };
            timer.Tick += (_, _) =>
            {
                if (next == answers.Length || window.OwnedWindows.OfType<Dialog>().FirstOrDefault(one => one.IsLoaded) is not { } dialog) return;
                var (text, button) = answers[next++];
                if (text is not null) ((TextBox)dialog.FindName("Field")).Text = text;
                said.Add(((TextBlock)dialog.FindName("Problem")).Text);
                var pressed = (Button)dialog.FindName(button);
                if (!pressed.IsEnabled) { said[^1] += "!"; pressed = (Button)dialog.FindName("CancelButton"); }
                pressed.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            };
            timer.Start();
            window.CommandOf(command).Run();
            timer.Stop();
            Settle();
            return said;
        }
        const string yes = "PrimaryButton", no = "CancelButton";
        Check(Answer("NewWorkspace", (" Desk ", yes)) is [""] && saved.Workspaces.Current == "Desk", "workspaces: New asks for a name");
        window.DetachSide("LeftPanel", true);
        Check(Answer("NewWorkspace", ("desk", yes), (null, no)).Count == 2 && saved.Workspaces.Current == "Desk" && !saved.Workspaces.Named("Desk")!.Saved.Panels.GetValueOrDefault("LeftPanel", new()).Floating, "workspaces: a name that is there is asked about, Cancel keeps the saved one");
        Check(Answer("NewWorkspace", ("Desk", yes), (null, yes)).Count == 2 && saved.Workspaces.Named("Desk")!.Saved.Panels["LeftPanel"].Floating, "workspaces: Replace saves the panels as they stand");
        Check(Answer("NewWorkspace", ("Compact", yes)) is ["A built-in workspace has this name!"] && Answer("NewWorkspace", ("  ", yes)) is ["!"], "workspaces: a built-in name and an empty one keep the button off");
        Check(Answer("RenameWorkspace", ("ROOM B", yes)) is ["Another workspace has this name!"] && Answer("RenameWorkspace", ("DESK", yes)) is [""] && saved.Workspaces.Current == "DESK", "workspaces: Rename refuses another one's name, the case of its own can change");
        Check(Answer("DeleteWorkspace", (null, no)).Count == 1 && saved.Workspaces.Has("DESK") && Answer("DeleteWorkspace", (null, yes)).Count == 1 && !saved.Workspaces.Has("DESK") && saved.Workspaces.Current == Workspaces.Usual, "workspaces: Delete asks first");

        // The file: what it keeps, an older one, a broken one
        saved.Save();
        var read = AppSettings.Load(AppSettings.DefaultPath).Workspaces;
        Check(read.Own is [{ Name: "room b" } one] && one.Saved.Panels["LeftPanel"].Side == DockSide.Right && read.Left.ContainsKey("Compact"), "workspaces: they are there after a restart");
        string other = AppSettings.DefaultPath + ".old";
        System.IO.File.WriteAllText(other, """{ "SideTab": "RightPanel", "Panels": { "LeftPanel": { "Width": 300 } } }""");
        var old = AppSettings.Load(other);
        Check(old.Workspaces.Current == Workspaces.Usual && old.SideTab == "RightPanel" && old.Panels["LeftPanel"].Width == 300, "workspaces: settings from before them keep the user's panels");
        System.IO.File.WriteAllText(other, """{ "Language": "ru", "Workspaces": { "Current": "Gone", "Own": [ null, { "Name": " " }, { "Name": "A", "Saved": { "Panels": null, "SideTab": "x" } } ], "Left": { "Lost": { "Panels": {} }, "A": null } } }""");
        var broken = AppSettings.Load(other);
        Check(broken is { Language: "ru", Workspaces: { Current: Workspaces.Usual, Left.Count: 0, Own: [{ Name: "A", Saved: { SideTab: null, Panels.Count: 0 } }] } }, "workspaces: what a hand-edited file has wrong is passed over, the rest is read");
        System.IO.File.Delete(other);

        Check(window.Session.Document.Serialize() == untouched, "workspaces: the project is not touched");
        saved.Workspaces = new();
        window.ResetBars();
        Settle();
        Settle();  // the inspector left its own window: its place is counted a frame later
        Check(saved.Panels.Count == 0 && Apart(), "workspaces: the usual one as at first");
        window.Close();
    }
}
