namespace Editor.Windows;

// Window › Workspace (05-125): the arrangements of the panels by name. The rules are in Workspaces.cs.
public partial class EditorWindow
{
    private const string OwnWorkspacePrefix = "Workspace:";  // the user's own are read at every opening of the menu, they have no keys

    private CommandMenu WorkspaceMenu(Func<bool> can)
    {
        Command Choice(string id, string name, Func<string> text) => new(id, () => UseWorkspace(name), can) { Name = text, On = () => settings.Workspaces.Current == name };
        Command[] builtIn = [.. Workspaces.BuiltIn.Select(name => Choice("Workspace" + name, name, () => Loc.T("Workspace" + name)))];
        Command?[] manage =
        [
            null,
            new Command("NewWorkspace", AskNewWorkspace, can),
            new Command("RenameWorkspace", AskWorkspaceName, () => can() && settings.Workspaces.CurrentIsOwn),
            new Command("DeleteWorkspace", AskDeleteWorkspace, () => can() && settings.Workspaces.CurrentIsOwn)
        ];
        return new("WorkspaceMenu", () =>
        [
            .. builtIn,
            .. settings.Workspaces.Own.Count > 0 ? [null, .. settings.Workspaces.Own.Select(one => Choice(OwnWorkspacePrefix + one.Name, one.Name, () => one.Name))] : Array.Empty<Command?>(),
            .. manage
        ]);
    }

    private PanelState PanelsNow() => new(new(settings.Panels), settings.SideTab, settings.ScreensFolded, settings.LayersFolded, settings.ControlBarHidden);

    private void PlacePanels(PanelState state)
    {
        fields.Finish();  // what is being typed is applied before its field goes
        settings.Panels = new(state.Panels);
        (settings.SideTab, settings.ScreensFolded, settings.LayersFolded, settings.ControlBarHidden) = (state.SideTab, state.ScreensFolded, state.LayersFolded, state.ControlBarHidden);
        ShowListHeads();
        UpdateControlBar();
        ShowCanvasOnly(false);
        foreach (var bar in bars) ApplyBar(bar);
        foreach (var card in SidePanels) if (Own(card) && !Behind(card)) StandOwn(card);  // a window that was there already has another place now
        ApplyArrange();
        ShowArrange();
        settings.Save();
        if (fitted) Fit();
    }

    // Public for the tests, which have no dialogs
    public void UseWorkspace(string name)
    {
        // Chosen again with the canvas alone, it brings the panels back
        if (settings.Workspaces.Current == name) { ShowCanvasOnly(false); return; }
        EndFilling();
        PlacePanels(settings.Workspaces.Go(name, PanelsNow()));
    }

    public void KeepWorkspace(string name)
    {
        settings.Workspaces.Keep(name, PanelsNow());
        settings.Save();
        Say(Loc.Format("WorkspaceKept", settings.Workspaces.Current));
    }

    public void RenameWorkspace(string name)
    {
        settings.Workspaces.Rename(name);
        settings.Save();
    }

    public void DeleteWorkspace()
    {
        EndFilling();
        PlacePanels(settings.Workspaces.Delete(PanelsNow()));
    }

    // The panel being filled may not be seen in the next workspace. A reset leaves it open: the tools have their own.
    private void EndFilling() => Customize(false);

    // The panels as the workspace has them saved
    public void ResetBars() => PlacePanels(settings.Workspaces.SavedOf(settings.Workspaces.Current));

    private void AskNewWorkspace()
    {
        var known = settings.Workspaces;
        if (Dialog.AskText(this, Loc.T("NewWorkspaceTitle"), Loc.T("WorkspaceName"), "", Loc.T("WorkspaceSave"), Loc.T("Cancel"),
            typed => typed.Trim() == "" ? "" : Workspaces.Reserved(typed) ? Loc.T("WorkspaceReserved") : null) is not { } name) return;
        if (known.Named(name) is { } old && Dialog.Ask(this, Loc.T("NewWorkspaceTitle"), Loc.Format("WorkspaceReplaceAsk", old.Name), Loc.T("WorkspaceReplace"), cancel: Loc.T("Cancel")) != DialogChoice.Primary) return;
        KeepWorkspace(name);
    }

    private void AskWorkspaceName()
    {
        var known = settings.Workspaces;
        if (Dialog.AskText(this, Loc.Format("RenameWorkspaceTitle", known.Current), Loc.T("WorkspaceName"), known.Current, Loc.T("RenameAction"), Loc.T("Cancel"),
            typed => typed.Trim() == "" ? "" : Workspaces.Reserved(typed) ? Loc.T("WorkspaceReserved")
                : known.Named(typed) is { } other && other.Name != known.Current ? Loc.T("WorkspaceTaken") : null) is { } name)
            RenameWorkspace(name);
    }

    private void AskDeleteWorkspace()
    {
        if (Dialog.Ask(this, Loc.T("DeleteWorkspaceTitle"), Loc.Format("WorkspaceDeleteAsk", settings.Workspaces.Current, Loc.T("Workspace" + Workspaces.Usual)),
            Loc.T("DeleteAction"), cancel: Loc.T("Cancel")) == DialogChoice.Primary) DeleteWorkspace();
    }
}
