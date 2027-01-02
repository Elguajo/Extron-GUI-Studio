using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;

namespace Editor.Windows;

// The editor's commands and the menu they stand in (05-034): one behind the editor's icon, as Figma's main menu. It always
// has the same commands: what cannot run now is dimmed.
public partial class EditorWindow
{
    private CommandMenu mainMenu = null!;
    private Dictionary<string, Command> commands = [];
    private LayerLook? copiedLook;  // kept while the window is open, for every project in it (05-058)
    private bool outlines;
    private OutlineLook? Outlines => outlines ? new(settings.OutlineHidden, settings.OutlineBounds) : null;
    private bool canvasOnly;  // Ctrl+\: the side panels and the toolbar are away for this run

    private static EditionLinks Links => Edition.Current.Links;
    private const string Upstream = "https://github.com/PopaSpinka/PopkaStudio";

    private void SetupCommands()
    {
        const ModifierKeys ctrl = ModifierKeys.Control, alt = ModifierKeys.Alt, shift = ModifierKeys.Shift;
        var alignment = AlignmentCommands.Create(() => Open() && session.CanAlign,
            (direction, toScreen) => CommitGeometry(() => session.AlignSelection(direction, toScreen)));
        var spacing = SpacingCommands.Create(() => Open() && session.CanSpace, axis => CommitGeometry(() => session.SpaceSelection(axis)),
            (axis, by) => Open() && session.CanStepGaps(axis, by), (axis, by) => CommitGeometry(() => session.StepSelectionGaps(axis, by)),
            axis => CommitGeometry(() => session.RemoveSelectionGaps(axis)));
        var size = SizeCommands.Create(() => Open() && session.CanMatch, axis => CommitGeometry(() => session.MatchSelection(axis)));
        var tidy = TidyCommands.Create(shape => Open() && session.CanTidy(shape), shape => CommitGeometry(() => session.TidySelection(shape)));
        var turn = TurnCommands.Create(way => Open() && session.CanTurn(way), way => session.TurnSelection(way));
        var order = OrderCommands.Create(up => Edit() && session.CanReorder(up), up => session.ReorderSelection(up), front => session.StackSelection(front));

        bool Always() => true;
        bool Open() => !WelcomeOpen;
        bool OtherTab() => row.Count > (WelcomeOpen ? 0 : 1);
        bool Chosen() => Open() && !session.Blank;  // the project has its panel
        bool Live() => Open() && !session.Trying;
        bool Edit() => Open() && session.CanEdit;
        bool Picked() => Edit() && session.Selection is not null;
        bool Pastable() => Edit() && LayerClipboard.HasLayers;
        // In Logic the same keys are the links' (05-084)
        bool Linking() => Open() && session.CanLink;
        string Named(string layers, string links) => Loc.T(session?.CanLink == true ? links : layers);
        Command Panel(string id, Func<bool> shown, Action<bool> show) => new(id, () => ShowPanel(shown, show), Live) { On = () => !canvasOnly && shown() };
        Command Example(string file) => new("Sample" + NameFrom(file), () => TryOpen(file), Always) { Name = () => NameFrom(file) };
        Command File(string id, string file) => new(id, () => TryOpen(file), Always) { Name = () => Path.GetFileName(file) };

        Command[] added = [.. Integration.Current.SelectMany(one => one.Commands(this))];
        mainMenu = new("MainMenu", [
            new Command("FindCommand", () => ShowPalette(true), Always, new Shortcut(Key.K, ctrl)) { Name = () => Loc.T(WelcomeOpen ? "HomeSearch" : "FindCommand"), WhileTyping = true, Icon = "IconFind" },
            null,
            // What the work is for: seen as soon as the menu opens, not inside File (05-045)
            .. added.Length > 0 ? [.. added, null] : Array.Empty<Command?>(),
            new CommandMenu("FileMenu",
                new Command("NewCommand", NewCanvas, Always, new Shortcut(Key.N, ctrl)) { WhileTyping = true },
                new Command("StartScreen", ShowWelcome, Open),
                new Command("Open", OpenProject, Always, new Shortcut(Key.O, ctrl)) { WhileTyping = true },
                new CommandMenu("RecentMenu", () => [.. settings.RecentProjects.Where(file => !string.IsNullOrWhiteSpace(file)).Take(HomePage.InMenu).Select(file => File("Recent:" + file, file))]),
                new CommandMenu("Samples", [.. SampleFiles.Select(Example)]),
                null,
                new Command("SaveProject", () => SaveInteractive(), Chosen, new Shortcut(Key.S, ctrl)) { WhileTyping = true },
                new Command("SaveAs", () => SaveInteractive(true), Chosen, new Shortcut(Key.S, ctrl | shift)) { WhileTyping = true },
                null,
                new Command("CloseTab", () => CloseTab(tab!), () => canResume && !WelcomeOpen, new Shortcut(Key.W, ctrl)) { WhileTyping = true },
                new Command("NextTab", () => StepTab(1), OtherTab, new Shortcut(Key.Tab, ctrl)) { WhileTyping = true },
                new Command("PreviousTab", () => StepTab(-1), OtherTab, new Shortcut(Key.Tab, ctrl | shift)) { WhileTyping = true },
                null,
                new Command("ExitCommand", Close, Always) { OtherKey = "Alt+F4" }),
            new CommandMenu("EditMenu",
                new Command("Undo", () => session.Undo(), () => Live() && session.CanUndo, new Shortcut(Key.Z, ctrl)),
                new Command("Redo", () => session.Redo(), () => Live() && session.CanRedo, new Shortcut(Key.Z, ctrl | shift)),
                null,
                // Illustrator's keys (05-075)
                new Command("CutLayers", CutLayers, Picked, new Shortcut(Key.X, ctrl)),
                new Command("CopyLayers", () => { if (session.CanLink) CopyLinks(); else CopyLayers(); }, () => Linking() ? session.SelectionLinks is not null : Picked(), new Shortcut(Key.C, ctrl)) { Name = () => Named("CopyLayers", "CopyLinks") },
                new Command("PasteLayers", () => { if (session.CanLink) session.GiveLinks(copiedLinks!); else PasteLayers(clip => session.Paste(clip, SeenMiddle())); }, () => Linking() ? session.CanTakeLinks(copiedLinks) : Pastable(), new Shortcut(Key.V, ctrl)) { Name = () => Named("PasteLayers", "PasteLinks") },
                new Command("PasteInPlace", () => PasteLayers(session.PasteInPlace), Pastable, new Shortcut(Key.V, ctrl | shift)),
                new Command("PasteOnPages", () => PasteLayers(clip => { if (!session.PasteOnPages(clip)) Say(Loc.T("PagesHaveIt")); }), Pastable, new Shortcut(Key.V, ctrl | alt | shift)),
                null,
                new Command("DuplicateAction", () => session.DuplicateSelection(), Picked, new Shortcut(Key.D, ctrl)),
                new Command("DeleteAction", () => { if (session.CanLink) session.DeleteSelectedLink(); else session.DeleteSelection(); }, () => Linking() ? session.SelectedLink is not null : Picked(), new Shortcut(Key.Delete)) { Name = () => Named("DeleteAction", "DeleteLink") },
                null,
                new Command("CopyLook", () => { copiedLook = session.SelectionLook; ShowArrange(); }, () => Edit() && session.Selected.Count == 1, new Shortcut(Key.C, ctrl | shift)),
                new Command("PasteLook", () => session.GiveLook(copiedLook!), () => Open() && session.CanTake(copiedLook), new Shortcut(Key.B, ctrl | shift)),
                null,
                new Command("SelectAll", () => session.SelectAll(), Edit, new Shortcut(Key.A, ctrl)),
                new Command("SelectSimilar", () => session.SelectSimilar(), () => Edit() && session.Similar.Count > session.Selected.Count),
                new Command("Deselect", () => session.Select(null), () => Live() && session.Selection is not null) { OtherKey = "Esc" },
                null,
                // Figma's key (05-122)
                new Command("FindLayers", () => ShowLayerSearch(true), () => Live() && !session.Blank, new Shortcut(Key.F, ctrl)) { WhileTyping = true }),
            new CommandMenu("ScreenMenu",
            [
                new Command("NewPage", () => AddScreen(false), Edit),
                new Command("NewPopup", () => AddScreen(true), Edit),
                null,
                new Command("RenameScreen", () => { session.Select(null); Rename(); }, () => Edit() && screenList.CanRename(session.ActiveScreen)) { Name = () => Loc.T("RenameAction"), OtherKey = "F2" },
                new Command("DuplicateScreen", DuplicateScreen, () => Edit() && screenList.CanCopy(session.ActiveScreen)) { Name = () => Loc.T("DuplicateAction") },
                new Command("DeleteScreen", DeleteScreen, () => Edit() && screenList.CanDelete(session.ActiveScreen)) { Name = () => Loc.T("DeleteAction") },
                new Command("MakeStartPage", () => session.SetStartPage(), () => Edit() && screenList.CanStart(session.ActiveScreen)),
                new Command("ArrangeScreens", () => { session.ArrangeScreens(); Fit(); }, () => Linking() && session.Screens.Count > 1),
                .. ProjectSetup.Current.Special is { } special ? [null, new Command(special.Id, () => session.ToggleSpecialScreen(), Edit) { Name = () => special.Name, On = () => screenList.SpecialOn }] : Array.Empty<Command?>()]),
            new CommandMenu("LayerMenu",
            [
                new CommandMenu("AddMenu", [.. ToolCatalog.All.Where(tool => tool.Mode == EditorMode.Design).Select(tool =>
                    new Command("Add" + tool.Title, () => TakeTool(tool.Name), () => Open() && CanTake(tool)) { Name = () => Loc.T("Kind." + tool.Name) })]),
                null,
                KeyObjectCommand.Create(() => session, Open, one => one.KeyObject ?? one.Selection),
                alignment.Selection, alignment.Screen, spacing, size, tidy, turn, order,
                null,
                .. LayerStateCommands.Create(() => session, Open),
                null,
                new Command("RenameLayer", Rename, () => Edit() && layerList.CanRename) { Name = () => Loc.T("RenameAction"), OtherKey = "F2" },
                new Command("EditText", () => EditText(session.Selection!), () => Edit() && session.Selected.Count == 1 && session.HasText(session.Selection)) { OtherKey = "Enter" }
            ]),
            new CommandMenu("ViewMenu",
                new Command("DesignCommand", () => SetMode(EditorMode.Design), Chosen, new Shortcut(Key.D1)) { Name = () => "Design", On = () => !session.Trying && session.Mode == EditorMode.Design },
                new Command("LogicCommand", () => SetMode(EditorMode.Logic), Chosen, new Shortcut(Key.D2)) { Name = () => "Logic", On = () => !session.Trying && session.Mode == EditorMode.Logic },
                new Command("TryCommand", ToggleTry, Chosen, new Shortcut(Key.D3)) { Name = () => "Try", On = () => session.Trying },
                null,
                new Command("ZoomIn", () => ZoomAt(1.25, Middle), Open, new Shortcut(Key.OemPlus, ctrl)) { WhileTyping = true },
                new Command("ZoomOut", () => ZoomAt(0.8, Middle), Open, new Shortcut(Key.OemMinus, ctrl)) { WhileTyping = true },
                new Command("Fit", Fit, Open, new Shortcut(Key.D0, ctrl)) { WhileTyping = true },
                new Command("ZoomFull", () => ZoomTo(1, Middle), Open, new Shortcut(Key.D1, ctrl)) { WhileTyping = true },
                null,
                new Command("DottedGrid", () => ShowGrid(!settings.DottedGrid), Open, new Shortcut(Key.OemQuotes, ctrl)) { WhileTyping = true, On = () => settings.DottedGrid },
                new CommandMenu("OutlineMenu",
                    // Illustrator's key, whose redo is Ctrl+Shift+Z alone, and Figma's. In a field Ctrl+Y is still the text's own redo.
                    new Command("OutlineView", () => ShowOutlines(!outlines), Edit, new Shortcut(Key.Y, ctrl), new Shortcut(Key.O, ctrl | shift)) { On = () => outlines },
                    new Command("OutlineHidden", () => ChangeOutlines(() => settings.OutlineHidden = !settings.OutlineHidden), Edit) { On = () => settings.OutlineHidden },
                    new Command("OutlineBounds", () => ChangeOutlines(() => settings.OutlineBounds = !settings.OutlineBounds), Edit) { On = () => settings.OutlineBounds }),
                new Command("HoverOutline", ToggleHoverOutline, Open) { On = () => settings.HoverOutline }),
            new CommandMenu("WindowMenu",
                Panel("LayersBar", () => SideSeen(LeftPanel), show => SeeSide(LeftPanel, show)),
                Panel("ControlBar", () => !settings.ControlBarHidden, ShowControlBar),
                Panel("ArrangeBar", () => !LayoutOf(ArrangeBar).Hidden, show => SetArrange(LayoutOf(ArrangeBar) with { Hidden = !show })),
                Panel("InspectorBar", () => SideSeen(RightPanel), show => SeeSide(RightPanel, show)),
                null,
                // The mouse does these by the panels' own heads, and their right click lists them. Here they were six lines for
                // two panels (05-125); without a mouse they are found by the command search.
                new Command("DetachLayers", () => ToggleSide(LeftPanel), Live) { On = () => Floating(LeftPanel), InMenu = false },
                new Command("DetachArrange", () => DetachArrange(!ArrangeFree), Edit) { On = () => ArrangeFree, InMenu = false },
                new Command("DetachInspector", () => ToggleSide(RightPanel), Live) { On = () => Floating(RightPanel), InMenu = false },
                new Command("LayersWindow", () => ToggleOwn(LeftPanel), Live) { On = () => Own(LeftPanel), InMenu = false },
                new Command("InspectorWindow", () => ToggleOwn(RightPanel), Live) { On = () => Own(RightPanel), InMenu = false },
                new Command("SideTabs", ToggleSideTabs, Live) { On = () => Tabbed, InMenu = false },
                WorkspaceMenu(Live),
                new Command("CanvasOnly", () => ShowCanvasOnly(!canvasOnly), Live, new Shortcut(Key.OemPipe, ctrl)) { WhileTyping = true, On = () => canvasOnly },
                new Command("CustomizeBar", () => Customize(!ArrangingBar), Live) { On = () => ArrangingBar },
                new Command("CustomizeTools", () => CustomizeTools(!ArrangingTools), Edit) { On = () => ArrangingTools },
                new Command("CustomizeSections", () => CustomizeSections(!ArrangingSections), Edit) { On = () => ArrangingSections },
                new Command("ResetBars", ResetBars, Open, new Shortcut(Key.D0, ctrl | alt)) { WhileTyping = true }),
            null,
            new Command("SettingsCommand", OpenSettings, Always, new Shortcut(Key.OemComma, ctrl)) { WhileTyping = true },
            new CommandMenu("HelpMenu",
                new Command("KeysCommand", ShowShortcuts, Always, new Shortcut(Key.OemQuestion, ctrl)) { WhileTyping = true },
                new Command("WhatsNew", () => ShowWhatsNew(true), () => Notes is not null),
                new Command("Website", () => Browse(Links.Site), Always),
                new Command("ReportProblem", () => Browse(Links.Issues), Always)),
            // The version is asked for in every report: seen as soon as the menu opens, not inside Help (05-072)
            new Command("About", () => ShowAbout(true), Always)]);
        commands = mainMenu.All().Select(item => item.Command).Where(command => !command.Id.StartsWith("Recent:", StringComparison.Ordinal) && !command.Id.StartsWith(OwnWorkspacePrefix, StringComparison.Ordinal))
            .ToDictionary(command => command.Id);
    }

    // Public for the tests, which read the menu without opening it
    public CommandMenu MainMenu => mainMenu;
    public Command CommandOf(string id) => commands[id];

    // The keys (05-034): the command that has them, the arrows (1 px, Shift 10 px, as PopkaStudio main.js) and Esc during
    // a drag. While a field is typed into only the commands that allow it; nothing during a gesture but Esc. False: the
    // key did nothing here. repeat: the key is held down; a switch turns once for a press. Public for the tests.
    public bool EditKey(Key key, ModifierKeys modifiers, bool repeat = false)
    {
        if (RowDragging || ScreenDragging) { if (key == Key.Escape) { EndRowDrag(); EndScreenDrag(); } return true; }
        bool typing = Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase;
        if (key == Key.Back && modifiers == ModifierKeys.None && !typing) key = Key.Delete;  // as in Figma: whatever Delete does (05-134)
        if (tool is not null && !typing) { if (key == Key.Escape) FinishTool(commit: false); return true; }
        if (commands.Values.FirstOrDefault(command => command.Has(key, modifiers)) is { } command)
            return (!typing || command.WhileTyping) && (repeat && command.On is not null || command.Run());
        // Held down it would open again what it has just closed
        if (key == Key.Enter && modifiers == ModifierKeys.None && !typing && !repeat && CanvasHasKeys) return commands["EditText"].Run();
        // One key for both names, as in Windows (05-134): the layer's, with nothing selected the screen's
        if (key == Key.F2 && modifiers == ModifierKeys.None && !typing && !repeat) return commands[session.Selection is null ? "RenameScreen" : "RenameLayer"].Run();
        if (typing || WelcomeOpen || modifiers is not (ModifierKeys.None or ModifierKeys.Shift) || !session.CanEdit || session.Selection is null) return false;
        int step = modifiers == ModifierKeys.Shift ? 10 : 1;
        (int dx, int dy) = key switch
        {
            Key.Left => (-step, 0), Key.Right => (step, 0), Key.Up => (0, -step), Key.Down => (0, step), _ => (0, 0)
        };
        if (dx == 0 && dy == 0) return false;
        if (session.SelectionLocked) SayLocked();
        else CommitGeometry(() => session.Nudge(dx, dy));
        return true;
    }

    // From a menu or the search: a field still being typed into is applied first, and the keys go back to the canvas
    private void RunFromMenu(Command command)
    {
        Surface.Focus();
        command.Run();
        UpdateControlBar();  // a switch there may show what was just turned
    }

    private Point Middle => new(Surface.ActualWidth / 2, Surface.ActualHeight / 2);

    // The name is typed over in its row of the list, as in Figma (05-134). With no row in sight it is in the right panel's
    // head, so that panel has to be there.
    private void Rename()
    {
        ChooseTool(ToolChoice.Move);  // the canvas tool has its touch panels there
        if (session.SelectedGroup is { } group ? NameGroup(group) : session.Selection is { } layer ? NameRow(LayerRows, layer) : NameRow(ScreenRows, session.ActiveScreen)) return;
        ShowInspectorPanel();
        UpdateLayout();
        InspectorCard.EditName();
    }

    private void ShowInspectorPanel()
    {
        ShowCanvasOnly(false);
        SeeSide(RightPanel, true);
    }

    private void Fold(Card card, bool folded)
    {
        if (folded && (card == RightPanel || Tabbed) && ArrangingSections) Customize(false);
        SetBar(bars.First(bar => bar.Card == card), LayoutOf(card) with { Folded = folded });
    }

    // With the canvas alone the command brings its panel back, folded away before or not
    private void ShowPanel(Func<bool> shown, Action<bool> show)
    {
        bool back = canvasOnly;
        ShowCanvasOnly(false);
        if (back && shown()) return;
        show(!shown());
    }

    private void ToggleSide(Card card)
    {
        ShowCanvasOnly(false);
        bool detach = !Floating(card);
        if (detach) PartSide(card);  // the panel named, not the one it shares the place with
        DetachSide(card.Name, detach);
    }

    private void ShowCanvasOnly(bool only)
    {
        if (canvasOnly == only) return;
        canvasOnly = only;
        PlaceSides();
        ShowArrange();
        UpdateControlBar();
        if (fitted) Fit();
    }

    private void ShowGrid(bool shown)
    {
        settings.DottedGrid = shown;
        settings.Save();
        UpdateStatus();
        Surface.Invalidate();
    }

    // The layers in lines instead of their look, in Design (05-105). It lasts until it is switched off or the window
    // closes: a project opened the next day without its colours would look broken. What it shows besides is kept (05-117).
    private void ShowOutlines(bool shown)
    {
        outlines = shown;
        UpdateStatus();
        // The key was redo before: whoever pressed it for that has to see the way back
        if (shown) Say(Loc.Format("OutlineOn", commands["OutlineView"].Keys));
        Surface.Invalidate();
    }

    private void ChangeOutlines(Action change)
    {
        change();
        settings.Save();
        Surface.Invalidate();
    }

    private void ToggleHoverOutline()
    {
        settings.HoverOutline = !settings.HoverOutline;
        settings.Save();
        Surface.Invalidate();
    }

    private void Browse(string address)
    {
        try { OpenAddress(address); }
        catch (Win32Exception ex) { Warn($"{address}\n\n{ex.Message}"); }
    }

    // "0.3.2-preview", without the commit the build adds after a plus
    public static string AppVersion => (typeof(EditorWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "").Split('+')[0];
}
