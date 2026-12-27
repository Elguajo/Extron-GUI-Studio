using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Editor.Core.Model;
using Editor.Windows;

// 05-074: what the home page does with the files: all the examples, files dragged in, a copy, another name, order and panel
internal static partial class Program
{
    static void CheckHomeFiles(string dir)
    {
        var saved = AppSettings.Current;
        saved.Panels.Clear();
        (saved.RecentProjects, saved.StarredProjects, saved.HomeList, saved.LastProject) = ([], [], false, null);
        saved.Language = Loc.Instance.Language = "en";
        string place = Directory.CreateDirectory(Path.Combine(dir, "Marriott")).FullName;
        string At(string name) => Path.Combine(place, name);
        string big = At("Room 10.jilo"), small = At("room 2.studio.json"), own = At("Bar.jilo"), broken = At("Broken.jilo"), gone = At("Gone.jilo");
        var room = Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json")));
        ProjectFile.Create(big, room).Dispose();
        ProjectFile.Create(small, Document.Create("portrait", "Door")).Dispose();
        ProjectFile.Create(own, Document.Create(new CanvasSize(600, 400), "Bar")).Dispose();
        File.WriteAllText(broken, "{");
        File.SetLastWriteTime(big, DateTime.Now.AddHours(-3));
        File.SetLastWriteTime(small, DateTime.Now.AddHours(-1));
        File.SetLastWriteTime(own, DateTime.Now.AddHours(-2));
        File.SetLastWriteTime(broken, DateTime.Now.AddHours(-4));
        saved.RecentProjects = [big, own, small, broken, gone];

        var window = new EditorWindow(null) { ShowActivated = false, ShowInTaskbar = false, Width = 1440 };
        window.Show();
        T Part<T>(string name) where T : class => (T)window.FindName(name);
        void Settle()
        {
            window.UpdateLayout();
            var frame = new DispatcherFrame();
            window.HomeRead.ContinueWith(_ => window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => frame.Continue = false));
            Dispatcher.PushFrame(frame);
            if (window.HomeRead.Exception is { } failed) throw failed;
            window.UpdateLayout();
        }
        string Shown() => string.Join(", ", window.FilesShown.Select(one => one.Name));
        HomeFile Of(string path) => window.FilesShown.Single(one => one.Path == path);
        void Choose(ContextMenu menu, string text) { menu.Items.Cast<MenuItem>().Single(item => (string)item.Header == text).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Settle(); }
        string Marked(ContextMenu menu) => (string)menu.Items.Cast<MenuItem>().Single(item => item.IsChecked).Header;
        TextBox Field(Dialog dialog) => (TextBox)dialog.FindName("Field");
        bool Ready(Dialog dialog) => ((Button)dialog.FindName("PrimaryButton")).IsEnabled;
        string Said(Dialog dialog) => ((TextBlock)dialog.FindName("Problem")).Text;
        void Name(HomeFile file, string item, Action<Dialog> answer) => Answer(() => Choose(window.FileMenu(file, window), item), answer);

        // Order and panel
        Settle();
        Check(Shown() == "Room 10, Bar, room 2, Broken, Gone" && Marked(window.HomeSortMenu()) == "Last opened" && Marked(window.HomePanelMenu()) == "All sizes", "home files: the last opened first, of all panels");
        Choose(window.HomeSortMenu(), "Last edited");
        Check(Shown() == "room 2, Bar, Room 10, Broken, Gone" && Part<TextBlock>("HomeSortText").Text == "Last edited", "home files: by the time of the last change, a missing file last");
        Choose(window.HomeSortMenu(), "Name");
        Check(Shown() == "Bar, Broken, Gone, room 2, Room 10" && AppSettings.Load(AppSettings.DefaultPath).HomeSort == "Name" && AutomationProperties.GetName(Part<Button>("HomeSortChoice")) == "Order: Name", "home files: by name, numbers by their value, and the order is kept");
        Check(string.Join(", ", window.HomePanelMenu().Items.Cast<MenuItem>().Select(item => item.Header)) == "All sizes, Landscape, Portrait, Full HD, Tablet, Own size", "home files: the panels to choose from");
        Choose(window.HomePanelMenu(), "Portrait");
        Check(Shown() == "room 2" && Marked(window.HomePanelMenu()) == "Portrait", "home files: one panel's projects, a file that cannot be read has none");
        Choose(window.HomePanelMenu(), "Own size");
        Check(Shown() == "Bar", "home files: canvases of their own size");
        Part<TextBox>("HomeSearch").Text = "room";
        Settle();
        Check(Shown() == "" && Part<UIElement>("HomeNothing").IsVisible, $"home files: the search looks within the chosen panel ({Shown()}, {Part<UIElement>("HomeNothing").IsVisible})");
        Choose(window.HomePanelMenu(), "Landscape");
        Check(Shown().Contains("Room 10") && !Shown().Contains("room 2"), "home files: another panel, the search stays");
        Part<TextBox>("HomeSearch").Text = "";
        Choose(window.HomePanelMenu(), "All sizes");
        Part<RadioButton>("HomeExamples").IsChecked = true;
        Settle();
        Check(Shown() == "Home, Audio, Restaurant, Boardroom" && !Part<UIElement>("HomeChoices").IsVisible && window.FilesShown.All(one => one.Picture is not null), "home files: all four examples in their own order, each with its picture");
        Check(string.Join(", ", new[] { "SampleHome", "SampleAudio", "SampleRestaurant", "SampleBoardroom" }.Select(id => window.CommandOf(id).Label)) == "Home, Audio, Restaurant, Boardroom", "home files: the examples are in the menu and the search of commands too");
        window.CommandOf("SampleRestaurant").Run();
        Settle();
        Check(!window.WelcomeOpen && window.Project!.Name == "Restaurant" && !saved.RecentProjects.Any(file => file.Contains("Restaurant")), "home files: an example opens as an example, not as a recent project");
        window.CloseTab(window.Project!);
        window.ShowWelcome();
        Part<RadioButton>("HomeRecent").IsChecked = true;
        Choose(window.HomeSortMenu(), "Last opened");

        // A copy of a project that is not open
        byte[] bytes = File.ReadAllBytes(big);
        // The window of another program may come forward and take the keyboard before the answer looks, so it is noted when a
        // field gets it
        object? typed = null;
        EventManager.RegisterClassHandler(typeof(TextBox), Keyboard.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((box, _) => typed = box), true);
        Name(Of(big), "Make a copy…", dialog =>
        {
            Check(dialog.Title == "Copy of Room 10" && Field(dialog) is { Text: "Room 10 copy", SelectedText: "Room 10 copy", IsFocused: true } && ReferenceEquals(typed, Field(dialog)) && Ready(dialog) && AutomationProperties.GetName(Field(dialog)) == "Project name", "copy: asks for the name, the usual one is ready to be typed over");
            Field(dialog).Text = "ROOM 10";
            Check(!Ready(dialog) && Said(dialog) == "This folder already has a file with that name.", "copy: a taken name is said at once");
            Field(dialog).Text = "Room?";
            Check(!Ready(dialog) && Said(dialog).StartsWith("Windows does not allow"), "copy: so is a name Windows does not take");
            Field(dialog).Text = " ";
            Check(!Ready(dialog) && Said(dialog) == "", "copy: no name, no copy");
            Field(dialog).Text = " Room 11 ";
            Check(Ready(dialog) && Said(dialog) == "", "copy: a good one clears it");
            Press(dialog, "PrimaryButton");
        });
        Settle();
        Check(File.ReadAllBytes(At("Room 11.jilo")).SequenceEqual(bytes) && Shown() == "Room 11, Room 10, Bar, room 2, Broken, Gone" && window.WelcomeOpen && window.Projects.Count == 0, "copy: the same bytes beside the original, first in the list, not opened");
        Name(Of(big), "Make a copy…", dialog => Press(dialog, "CancelButton"));
        Check(Directory.GetFiles(place).Length == 5, "copy: Cancel makes nothing");
        Check(!window.FileMenu(Of(gone), window).Items.Cast<MenuItem>().Where(item => item.Header is "Make a copy…" or "Rename…").Any(item => item.IsEnabled), "home files: a missing file is neither copied nor renamed");

        // 05-079: a state looked at in the editor is not the project: its picture here stays Normal
        byte[] Pixels()
        {
            window.ShowWelcome();
            Settle();
            var picture = (System.Windows.Media.Imaging.BitmapSource)Of(big).Picture!;
            var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4];
            picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
            return pixels;
        }
        window.Open(big);
        var usual = Pixels();
        window.Open(big);
        window.Session.Select(window.Session.Screen(window.Session.StartPage!).Layers.First(layer => layer.Kind == "button").Key);
        window.Session.ShowState("feedback");
        var looked = Pixels();
        Check(window.Session.ShownState == "feedback" && looked.SequenceEqual(usual), "home files: a button looked at in Feedback is Normal in the project's picture");

        // An open project with unsaved work: the copy has it, the new name keeps it
        window.Open(big);
        window.Session.Select(window.Session.Screens[0].Layers[0].Key);
        window.Session.DeleteSelection();
        window.FlushDraft();
        Check(window.Modified && Directory.GetFiles(place, ".Room 10.jilo.*.draft").Length == 1, "rename: a project with a draft beside it");
        window.ShowWelcome();
        Settle();
        Name(Of(big), "Make a copy…", dialog => { Field(dialog).Text = "Now"; Press(dialog, "PrimaryButton"); });
        Settle();
        Check(ProjectFile.Peek(At("Now.jilo")).Serialize() == window.Session.Document.Serialize() && File.ReadAllBytes(big).SequenceEqual(bytes), "copy: an open project is copied with its unsaved work, its own file stays");
        Choose(window.FileMenu(Of(big), window), "Add to starred");
        Name(Of(big), "Rename…", dialog =>
        {
            Check(dialog.Title == "Rename Room 10" && Field(dialog).Text == "Room 10" && Ready(dialog), "rename: starts from the name it has");
            Field(dialog).Text = "Lobby";
            Press(dialog, "PrimaryButton");
        });
        Settle();
        string lobby = At("Lobby.jilo");
        Check(!File.Exists(big) && File.ReadAllBytes(lobby).SequenceEqual(bytes) && Shown().Contains("Lobby") && !Shown().Contains("Room 10") && window.StarredShown.Single().Path == lobby && saved.LastProject == lobby, "rename: the file, its place in the list and its star");
        var tab = window.Projects.Single();
        Check(tab is { Name: "Lobby", Modified: true } && tab.File!.Path == lobby && Directory.GetFiles(place, ".Room 10*").Length == 0 && Directory.GetFiles(place, ".Lobby.jilo.*.draft").Length == 1, "rename: the open tab has the new name, its unsaved work and its draft");
        window.ShowTab(tab);
        window.SaveProject();
        Check(!window.Modified && window.Title.Contains("Lobby.jilo") && ProjectFile.Peek(lobby).Serialize() == window.Session.Document.Serialize() && !File.Exists(big), "rename: the next save goes to the new file");
        window.ShowWelcome();
        Settle();

        // A project held elsewhere is refused in words, and everything stays
        using (ProjectFile.Open(small))
        {
            var texts = new List<string>();
            void Refused()
            {
                window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
                {
                    var ask = Dialogs().Single();
                    Field(ask).Text = "Door";
                    window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => { var warning = Dialogs().Single(); texts.Add(((TextBlock)warning.FindName("Message")).Text); Press(warning, "PrimaryButton"); });
                    Press(ask, "PrimaryButton");
                });
                Choose(window.FileMenu(Of(small), window), "Rename…");
            }
            Refused();
            Check(texts is [var text] && text.Contains("open in another editor window") && File.Exists(small) && Of(small).Name == "room 2", "rename: a project open in another editor window keeps its name");
        }
        Name(Of(small), "Rename…", dialog => { Field(dialog).Text = "Room 2"; Press(dialog, "PrimaryButton"); });
        Settle();
        Check(Directory.GetFiles(place, "*.studio.json").Select(Path.GetFileName).Single() == "Room 2.studio.json" && Shown().Contains("Room 2"), "rename: the letters' case alone, and the ending stays");
        Check(System.Windows.Input.FocusManager.GetFocusedElement(window) is FrameworkElement { DataContext: HomeFile { Name: "Room 2" } }, "rename: the keyboard is on the renamed project");

        // Files dragged in, through the interface the Explorer itself calls
        Check(Part<FrameworkElement>("HomeScroll").AllowDrop && Part<FrameworkElement>("Surface").AllowDrop, "drop: taken anywhere in the window");
        string note = At("Note.txt");
        File.WriteAllText(note, "");
        var target = new DropTarget(window);
        var frameShown = Part<UIElement>("DropFrame");
        Check(target.Enter(note) == DragDropEffects.None && !frameShown.IsVisible, "drop: a file that is no project is not taken");
        target.Leave();
        Check(target.Enter(place) == DragDropEffects.None, "drop: nor is a folder");
        target.Leave();
        Check(target.Enter(note, own) == DragDropEffects.Copy && frameShown.IsVisible, "drop: a project among the files is, and the window says so");
        target.Leave();
        Settle();
        Check(!frameShown.IsVisible && window.Projects.Count == 1, "drop: taken away again, nothing opens");
        target.Enter(note, own, At("Room 2.studio.json"));
        Check(target.Drop() == DragDropEffects.Copy && window.Projects.Count == 1, "drop: the Explorer has its answer before the files open");
        Settle();
        Check(!frameShown.IsVisible && !window.WelcomeOpen && string.Join(", ", window.Projects.Select(one => one.Name)) == "Lobby, Bar, Room 2" && window.Project!.Name == "Room 2", "drop: each project opens in a tab of its own");
        target.Enter(own);
        target.Drop();
        Settle();
        Check(window.Projects.Count == 3 && window.Project!.Name == "Bar", "drop: over an open project; one that is open already is shown");
        window.CommandOf("SettingsCommand").Run();
        Check(target.Enter(own) == DragDropEffects.None, "drop: not under the settings");
        target.Leave();
        window.ShowSettings(false);
        window.ShowWelcome();
        window.CommandOf("About").Run();
        Settle();
        Check(target.Enter(own) == DragDropEffects.None && !frameShown.IsVisible, "drop: nor under About");
        target.Leave();
        window.ShowAbout(false);
        Settle();
        Check(window.WelcomeOpen && FocusManager.GetFocusedElement(window) == Part<UIElement>("HomeScroll"), "about: closed over the Home page, the keys go back to it");
        window.Close();
        (saved.RecentProjects, saved.StarredProjects, saved.HomeSort) = ([], [], "Opened");
        saved.Save();
        File.WriteAllText(At("settings.json"), """{ "HomeSort": "Size" }""");
        Check(AppSettings.Load(At("settings.json")).HomeSort == "Opened", "home files: an unknown order is the usual one");
    }

    static IEnumerable<Dialog> Dialogs() => PresentationSource.CurrentSources.OfType<PresentationSource>().Select(s => s.RootVisual).OfType<Dialog>();

    // The window's own IDropTarget, called as OLE calls it
    sealed class DropTarget
    {
        private delegate int EnterCall(IntPtr self, IntPtr data, uint keys, long at, ref uint effect);
        private delegate int LeaveCall(IntPtr self);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetProp(IntPtr window, string name);

        private readonly IntPtr self;
        private readonly long at;
        private IntPtr data;

        public DropTarget(Window window)
        {
            self = GetProp(new WindowInteropHelper(window).Handle, "OleDropTargetInterface");
            Check(self != IntPtr.Zero, "drop: the window is registered with OLE");
            var middle = window.PointToScreen(new Point(window.ActualWidth / 2, window.ActualHeight / 2));
            at = (long)(int)middle.Y << 32 | (uint)(int)middle.X;
        }

        private T Call<T>(int slot) where T : Delegate => Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(self), slot * IntPtr.Size));

        public DragDropEffects Enter(params string[] files)
        {
            data = Marshal.GetComInterfaceForObject<DataObject, System.Runtime.InteropServices.ComTypes.IDataObject>(new DataObject(DataFormats.FileDrop, files));
            return Send(3);
        }

        public DragDropEffects Drop() { var effect = Send(6); Marshal.Release(data); return effect; }
        public void Leave() { Marshal.ThrowExceptionForHR(Call<LeaveCall>(5)(self)); Marshal.Release(data); }

        private DragDropEffects Send(int slot)
        {
            uint effect = (uint)(DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link);
            Marshal.ThrowExceptionForHR(Call<EnterCall>(slot)(self, data, 1, at, ref effect));
            return (DragDropEffects)effect;
        }
    }
}
