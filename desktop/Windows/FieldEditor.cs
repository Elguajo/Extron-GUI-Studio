using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;

namespace Editor.Windows;

// What the typing in a field asks of the window around it. The session and the model change with the shown tab, so they
// are asked for each time.
internal interface IFieldHost
{
    EditorSession Session { get; }
    InspectorModel Inspector { get; }
    bool Refreshing { get; }  // the panels are being filled: a field that loses the keyboard now is not applied
    void LeaveField();  // the keyboard goes to the canvas
    void DragField(string field, TextBox box);  // the name of the field is pressed: X, Y, W and H are pulled by it
    void Refuse(string reason);
    void RefreshPanel();
}

// The typing in a field of the inspector and of the Control Panel, the same for both; InspectorModel says what a field
// writes. Focus opens the edit and selects the value, Enter and leaving apply it, Esc brings the former value back. Out of
// the window since 05-091. The style of the fields (EditValue) turns it on with Edits, the window gives itself as Current.
public sealed class FieldEditor
{
    // The box typed into, and whose card it belongs to: opening another project replaces the model
    private sealed record OpenField(TextBox Box, InspectorModel Card, FieldEdit Edit);
    private readonly IFieldHost host;
    private OpenField? open;

    internal FieldEditor(IFieldHost host) => this.host = host;

    // The typing on the canvas, which ends together with that in the fields
    internal CanvasText? Words { get; set; }

    internal bool Typing => open is not null || Words?.Typing == true;
    internal bool IsTyping(TextBox box) => open?.Box == box;

    // Applies the field still being typed into, by taking the keyboard from it
    internal void Finish()
    {
        if (open is not null) host.LeaveField();
        Words?.Finish();
    }

    // Drops the edit once another layer, screen or project took the card: a reused box must not keep the previous one's
    internal void DropForeign()
    {
        Words?.Follow();
        if (open is not { } field || (field.Card == host.Inspector && host.Inspector.Holds(field.Edit))) return;
        Close();
        host.LeaveField();
    }

    // ---------- What the style and the window set ----------

    public static readonly DependencyProperty CurrentProperty = DependencyProperty.RegisterAttached("Current", typeof(FieldEditor), typeof(FieldEditor),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits));
    public static FieldEditor? GetCurrent(DependencyObject of) => (FieldEditor?)of.GetValue(CurrentProperty);
    public static void SetCurrent(DependencyObject of, FieldEditor? editor) => of.SetValue(CurrentProperty, editor);

    public static readonly DependencyProperty EditsProperty = DependencyProperty.RegisterAttached("Edits", typeof(bool), typeof(FieldEditor),
        new PropertyMetadata(false, EditsChanged));
    public static bool GetEdits(DependencyObject of) => (bool)of.GetValue(EditsProperty);
    public static void SetEdits(DependencyObject of, bool edits) => of.SetValue(EditsProperty, edits);

    private static void EditsChanged(DependencyObject of, DependencyPropertyChangedEventArgs e)
    {
        if (of is not TextBox box) return;
        box.PreviewMouseLeftButtonDown -= MouseDown;
        box.GotKeyboardFocus -= GotFocus;
        if (e.NewValue is not true) return;
        box.PreviewMouseLeftButtonDown += MouseDown;
        box.GotKeyboardFocus += GotFocus;
    }

    // Let focus select the entire value on the first click. Subsequent clicks can place the caret.
    private static void MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not TextBox { Tag: string, IsKeyboardFocusWithin: false, IsReadOnly: false } box) return;
        e.Handled = true;
        box.Focus();
    }

    private static void GotFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox { Tag: string field } box) GetCurrent(box)?.Open(box, field);
    }

    // ---------- The name of a field ----------

    // On the frame of a field: X, Y, W or H while it may be pulled by its name, else null (05-104). The frame, not the letter
    // in it, which is too small to take: all that is left of the box counts.
    public static readonly DependencyProperty DragsProperty = DependencyProperty.RegisterAttached("Drags", typeof(string), typeof(FieldEditor),
        new PropertyMetadata(null, DragsChanged));
    public static string? GetDrags(DependencyObject of) => (string?)of.GetValue(DragsProperty);
    public static void SetDrags(DependencyObject of, string? field) => of.SetValue(DragsProperty, field);

    private static void DragsChanged(DependencyObject of, DependencyPropertyChangedEventArgs e)
    {
        if (of is not Border frame) return;
        frame.QueryCursor -= NameCursor;
        frame.PreviewMouseLeftButtonDown -= NameDown;
        if (!FieldDragTool.Takes((string?)e.NewValue)) return;
        frame.QueryCursor += NameCursor;
        frame.PreviewMouseLeftButtonDown += NameDown;
    }

    private static TextBox? BoxOf(Border frame) => (frame.Child as Panel)?.Children.OfType<TextBox>().FirstOrDefault();
    private static bool OverName(Border frame, MouseEventArgs e) => BoxOf(frame) is { } box && e.GetPosition(box).X < 0;

    private static void NameCursor(object sender, QueryCursorEventArgs e)
    {
        if (!OverName((Border)sender, e)) return;
        e.Cursor = Cursors.SizeWE;
        e.Handled = true;
    }

    private static void NameDown(object sender, MouseButtonEventArgs e)
    {
        var frame = (Border)sender;
        if (!OverName(frame, e) || GetCurrent(frame) is not { } editor) return;
        e.Handled = true;
        editor.Finish();  // what is typed is applied first: the pull starts from it
        editor.host.DragField(GetDrags(frame)!, BoxOf(frame)!);
    }

    // ---------- One edit ----------

    // The open box is listened to by the editor itself: it may lose the keyboard when it is no longer in the window
    private void Open(TextBox box, string field)
    {
        if (host.Inspector.Begin(field, box.Text) is not { } edit) return;
        Close();
        open = new(box, host.Inspector, edit);
        box.LostKeyboardFocus += LostFocus;
        box.PreviewKeyDown += KeyDown;
        box.SelectAll();
        if (ControlCatalog.RoleOf(field) is { } role) host.Session.ShowState(role);
    }

    private void Close()
    {
        if (open is not { Box: { } box }) return;
        box.LostKeyboardFocus -= LostFocus;
        box.PreviewKeyDown -= KeyDown;
        open = null;
    }

    private void LostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (open is not { } field) return;
        Close();
        if (!host.Refreshing) Apply(field);
    }

    private void KeyDown(object sender, KeyEventArgs e)
    {
        if (open is not { } field || e.Key is not (Key.Enter or Key.Escape)) return;
        Close();
        if (e.Key == Key.Enter) Apply(field); else BringBack(field);
        host.LeaveField();
        e.Handled = true;
    }

    // As typing does it: a plain Text = would drop the binding, and the field would miss the next undo (05-099)
    private static void BringBack(OpenField field) => field.Box.SetCurrentValue(TextBox.TextProperty, field.Edit.Original);

    private void Apply(OpenField field)
    {
        if (field.Card != host.Inspector) return;
        try { field.Card.Apply(field.Edit, field.Box.Text); }
        catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException)
        {
            BringBack(field);
            host.Refuse(ex.Message);
        }
        host.RefreshPanel();  // " 0112" gives the same number: the document is silent, the field is not left so
    }
}
