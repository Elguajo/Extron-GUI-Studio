using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Extron.Studio.Canvas;
using Extron.Studio.Core;

namespace Extron.Studio.Windows;

// The bottom bar's tools (04-006), built from ToolCatalog: this file knows none of them by name but Move, Hand and Canvas
public partial class EditorWindow
{
    private readonly ToolChoice choice = new();
    private readonly Dictionary<string, RadioButton> toolButtons = [];

    private void SetupTools()
    {
        foreach (var tool in ToolCatalog.All)
        {
            var button = new RadioButton { Name = tool.Title + "Tool", Style = (Style)FindResource("Tool"), Tag = Glyph("Icon" + tool.Title) };
            AutomationProperties.SetName(button, tool.Title);
            RegisterName(button.Name, button);
            toolButtons[tool.Name] = button;
            (tool.Mode switch { null => CommonTools, EditorMode.Design => DesignTools, _ => LogicTools }).Children.Add(button);
            button.IsChecked = tool.Name == choice.Chosen;
            button.Checked += (_, _) => { choice.Choose(tool.Name); ShowTool(); ShowPresets(); };
        }
    }

    // The language or the keys changed
    private void LabelTools()
    {
        foreach (var tool in ToolCatalog.All) toolButtons[tool.Name].ToolTip = Loc.Format(tool.Title + "ToolTip", ToolLetter(tool) is { } letter ? $" ({letter})" : "");
    }

    private void ChooseTool(string name) => toolButtons[name].IsChecked = true;

    // An empty canvas has nothing to draw on until it has its panel
    private bool CanTake(CanvasToolInfo tool) => tool.In(session.Mode) && !session.Trying && (!session.Blank || tool.Mode is null || tool.Name == ToolChoice.Canvas);

    // From a key or a menu: the canvas tool needs the right panel, where its touch panels stand
    private void TakeTool(string name)
    {
        if (name == ToolChoice.Canvas) ShowInspectorPanel();
        ChooseTool(name);
    }

    // A letter chooses its tool (Keymap; V and H are Move and Hand at first); Space holds Hand while it is down, then Move (or Hand) is back, as in Figma.
    // Not in a text field and not in Try (Try's mouse is a finger). Public for the tests, which have no keyboard.
    public bool ToolKey(Key key, bool down, bool repeat = false)
    {
        // Wherever Space comes up, Try and Settings too, the hand it held goes with it (05-029)
        if (key == Key.Space && !down && LetHandGo()) return true;
        if (session.Trying || Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase) return false;
        switch (key)
        {
            case Key.Escape when down && choice.Draws: ChooseTool(ToolChoice.Move); return true;
            case Key.Space:
                if (repeat) return true;
                choice.HoldHand(down);
                ShowTool();
                return true;
            case >= Key.A and <= Key.Z when down && ToolFor(key) is { } tool && CanTake(tool):
                TakeTool(tool.Name);
                return true;
            default: return false;
        }
    }

    private bool LetHandGo()
    {
        if (!choice.HandHeld) return false;
        choice.HoldHand(false);
        ShowTool();
        return true;
    }

    // Hand: the view moves under the mouse and nothing is outlined. WPF has no open hand; SizeAll says "moves".
    private void ShowTool()
    {
        Surface.Cursor = ActiveTool switch { ToolChoice.Hand => Cursors.SizeAll, ToolChoice.Move => null, _ => Cursors.Cross };
        if ((choice.Draws || ActiveTool != ToolChoice.Move) && (hover ?? hoverLink) is not null) { hover = hoverLink = null; Surface.Invalidate(); }
    }

    // The tool the mouse has now
    public string ActiveTool => choice.Active(session);
    public bool ToolBarShown => ToolBar.Visibility == Visibility.Visible;
    public string ModeTools => DesignTools.Visibility == Visibility.Visible ? "Design" : LogicTools.Visibility == Visibility.Visible ? "Logic" : "";
}
