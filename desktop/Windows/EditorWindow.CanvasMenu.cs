using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Editor.Canvas;
using Editor.Core.Editing;

namespace Editor.Windows;

// The right button on the canvas in Design (05-134), as in Figma: the commands for what lies under the mouse. The order of
// the layers is not here: it stands on the arrange panel by the owner's decision of 22.12.2026.
public partial class EditorWindow
{
    // Public for the tests, which read the menu without opening it. null: nothing to offer here.
    public ContextMenu? CanvasMenu(Point at)
    {
        if (!session.CanEdit || session.Blank || Gesture || panFrom is not null) return null;
        words.Finish();
        var spot = CanvasInput.Menu(session, camera, at.X, at.Y, Outlines);
        var menu = Menu(Surface);
        menu.Placement = PlacementMode.MousePoint;
        (menu.FontFamily, menu.FontSize) = (FontFamily, FontSize);  // as the main menu's, not Windows' menu font
        FillMenu(menu, new("CanvasMenu", CanvasEntries(spot)));
        return menu;
    }

    private object?[] CanvasEntries(MenuSpot spot)
    {
        Command Of(string id) => commands[id];
        string? under = spot.Layers.FirstOrDefault(layer => session.IsSelected(layer.Key))?.Key ?? session.Selection;
        var paste = new Command("PasteHere", () => PasteLayers(clip => session.PasteHere(clip, spot.At!.Value.X, spot.At.Value.Y)), () => spot.At is not null && Of("PasteLayers").Can);
        // One layer that a click takes anyway needs no list
        object?[] choose = spot.Layers.Count > (spot.Own ? 1 : 0) ? [new CommandMenu("SelectLayerMenu", [.. spot.Layers.Select(LayerLine)]), null] : [];
        if (spot.Own) return
        [
            Of("CutLayers"), Of("CopyLayers"), paste, Of("DuplicateAction"), null,
            Of("CopyLook"), Of("PasteLook"), KeyObjectCommand.Create(() => session, () => true, _ => under), null,
            .. choose,
            Of("EditText"), Of("RenameLayer"), null,
            Of("GroupLayers"), Of("UngroupLayers"), Of("LockLayer"), Of("HideLayer"), null,
            Of("DeleteAction")
        ];
        if (spot.Screen is null) return [Of("NewPage"), Of("NewPopup"), null, Of("Fit")];
        return
        [
            paste, Of("PasteInPlace"), Of("SelectAll"), null,
            .. choose,
            Of("UnlockAll"), Of("ShowAll"), null,
            Of("RenameScreen"), Of("DuplicateScreen"), Of("MakeStartPage"), null,
            Of("DeleteScreen")
        ];
    }

    // A locked one shows its lock in the place of its kind
    private Command LayerLine(LayerView layer) => new("SelectLayer:" + layer.Key, () => session.Select(layer.Key), () => session.Layer(layer.Key) is not null)
    {
        Name = () => layer.Name, Icon = layer.Locked ? "IconLockLayer" : PanelItems.IconOfKind(layer.Kind)
    };
}
