using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;
using Editor.Windows;

internal static partial class Program
{
    // The typing in a field without the editor's window (05-091)
    private sealed class FieldHost(EditorSession session) : IFieldHost
    {
        public EditorSession Session => session;
        public InspectorModel Inspector { get; set; } = new(session);
        public bool Refreshing { get; set; }
        public int Left, Renewed;
        public string? Refused, Pulled;
        public void LeaveField() => Left++;
        public void DragField(string field, TextBox box) => Pulled = field;
        public void Refuse(string reason) => Refused = reason;
        public void RefreshPanel() => Renewed++;
    }

    static void CheckFieldEditor(StudioDocument home)
    {
        var session = new EditorSession(home);
        session.Select("mute");
        var host = new FieldHost(session);
        var fields = new FieldEditor(host);
        // As the window has it: the editor is given above, the style of the box turns the typing on
        var style = new Style(typeof(TextBox));
        style.Setters.Add(new Setter(FieldEditor.EditsProperty, true));
        var box = new TextBox { Tag = "name", Text = "Mute", Style = style };
        var around = new StackPanel { Children = { box } };
        FieldEditor.SetCurrent(around, fields);
        using var source = new System.Windows.Interop.HwndSource(0, 0, 0, 0, 0, "keys", IntPtr.Zero);
        void Enter() => box.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, null, box) { RoutedEvent = Keyboard.GotKeyboardFocusEvent });
        void Leave() => box.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, box, null) { RoutedEvent = Keyboard.LostKeyboardFocusEvent });
        bool Press(Key key)
        {
            var pressed = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            box.RaiseEvent(pressed);
            return pressed.Handled;
        }
        string Name() => session.Layer("mute")!.Name;
        string before = Name();
        void Type(string text) { box.Tag = "name"; box.Text = Name(); Enter(); box.Text = text; }

        Type("Quiet");
        Check(fields.Typing && fields.IsTyping(box) && !Press(Key.A) && Name() == before, "a field: nothing is written while it is typed into");
        Check(Press(Key.Escape) && !fields.Typing && box.Text == before && Name() == before && !session.CanUndo && host.Left == 1,
            "a field: Esc brings the former value back and edits nothing");
        Leave();
        Check(Name() == before && host.Renewed == 0, "a field: leaving after Esc writes nothing");

        Type("Quiet");
        Check(Press(Key.Enter) && !fields.Typing && Name() == "Quiet" && host is { Left: 2, Renewed: 1 }, "a field: Enter writes the value once");
        Leave();
        Check(host.Renewed == 1 && session.Undo() && Name() == before && !session.CanUndo, "a field: Enter and leaving are one step of undo");

        box.Tag = "controlId";
        box.Text = session.Layer("mute")!.Data["controlId"]!.ToString();
        string number = box.Text;
        Enter();
        box.Text = "0";
        Leave();
        Check(host.Refused is { Length: > 0 } && box.Text == number && !session.CanUndo && !fields.Typing, "a field: a refused value is explained and the former one returns");

        // In the panels the box shows its value through a one-way binding, and typing keeps it. Bringing the former value
        // back has to keep it too: otherwise the field misses the next undo (05-099)
        void Bind(FieldPair row, string property)
        {
            box.Tag = property;
            box.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding(nameof(FieldPair.LeftValue)) { Source = row, Mode = System.Windows.Data.BindingMode.OneWay });
            Enter();
        }
        var name = new FieldPair("name", before);
        Bind(name, "name");
        box.SetCurrentValue(TextBox.TextProperty, "Quiet");
        bool returned = Press(Key.Escape) && box.Text == before;
        name.UpdateValues("Undone", null!);
        Check(returned && box.Text == "Undone", "a field: after Esc it still follows its value");
        var id = new FieldPair("controlId", number);
        Bind(id, "controlId");
        box.SetCurrentValue(TextBox.TextProperty, "0");
        Leave();
        returned = box.Text == number;
        id.UpdateValues("8199", null!);
        Check(returned && box.Text == "8199", "a field: after a refused value it still follows its value");

        // The box is gone from the window before the keyboard is
        Type("Gone");
        around.Children.Clear();
        Leave();
        Check(!fields.Typing && Name() == "Gone" && session.Undo(), "a field: taken out of the panel, it still ends");
        around.Children.Add(box);

        Type("Late");
        host.Refreshing = true;
        Leave();
        host.Refreshing = false;
        Check(!fields.Typing && Name() == before, "a field: lost while the panels are filled, it writes nothing");

        Type("Other");
        int left = host.Left;
        fields.DropForeign();
        bool kept = fields.Typing && host.Left == left;
        session.Select("volume");
        fields.DropForeign();
        Leave();
        Check(kept && !fields.Typing && host.Left == left + 1 && Name() == before && session.Layer("volume")!.Name != "Other", "a field: another layer drops the edit, the same one keeps it");

        session.Select("mute");
        Type("Next project");
        host.Inspector = new(session);  // another tab brings its own model
        Leave();
        Check(!fields.Typing && Name() == before, "a field: another project's model does not take the edit");

        fields.Finish();
        Check(host.Left == left + 1, "a field: with nothing typed into, the keyboard stays where it is");
        box.Style = null;
        Type("Off");
        Check(!fields.Typing, "a field: without the style a box is not a field");
    }
}
