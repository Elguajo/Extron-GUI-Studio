using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Extron.Studio.Windows;

public enum DialogChoice { Cancel, Primary, Secondary }

// The app's own message box: the system one draws Windows XP's buttons without a manifest, and never the app's look.
// Esc, Alt+F4 and Cancel answer Cancel; Enter answers the focused button, at first the primary one.
public partial class Dialog : Window
{
    public DialogChoice Choice { get; private set; }

    public Dialog(Window owner, string title, string message, string primary, string? secondary = null, string? cancel = null)
    {
        InitializeComponent();
        Title = Heading.Text = title;
        Message.Text = message;
        Setup(PrimaryButton, primary, DialogChoice.Primary);
        Setup(SecondaryButton, secondary, DialogChoice.Secondary);
        Setup(CancelButton, cancel, DialogChoice.Cancel);
        // A window that was never shown has no handle to own another one
        if (owner.IsLoaded) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;
        PreviewKeyDown += KeyPressed;
        Loaded += (_, _) => Appear();
    }

    public static DialogChoice Ask(Window owner, string title, string message, string primary,
        string? secondary = null, string? cancel = null) => Show(owner, new Dialog(owner, title, message, primary, secondary, cancel));

    // One line of text, or null. problem: why it cannot be taken; empty says nothing and still keeps the button off.
    public static string? AskText(Window owner, string title, string label, string text, string primary, string cancel, Func<string, string?> problem)
    {
        var dialog = new Dialog(owner, title, "", primary, cancel: cancel);
        dialog.MessagePart.Visibility = Visibility.Collapsed;
        dialog.FieldPart.Visibility = Visibility.Visible;
        AutomationProperties.SetName(dialog.Field, label);
        void Look()
        {
            string? wrong = problem(dialog.Field.Text);
            (dialog.Problem.Text, dialog.PrimaryButton.IsEnabled) = (wrong ?? "", wrong is null);
        }
        dialog.Field.TextChanged += (_, _) => Look();
        dialog.Field.Text = text;
        Look();
        return Show(owner, dialog) == DialogChoice.Primary ? dialog.Field.Text.Trim() : null;
    }

    private static DialogChoice Show(Window owner, Dialog dialog)
    {
        ShowOver(owner, dialog);
        return dialog.Choice;
    }

    // The window behind dims, as under Settings
    public static void ShowOver(Window owner, Window dialog)
    {
        var root = owner.Content as Grid;
        var shade = new Border().Themed(Border.BackgroundProperty, "Shade");
        Grid.SetRowSpan(shade, Math.Max(1, root?.RowDefinitions.Count ?? 1));
        root?.Children.Add(shade);
        try { dialog.ShowDialog(); }
        finally { root?.Children.Remove(shade); }
    }

    private void Setup(Button button, string? text, DialogChoice choice)
    {
        if (text is null) { button.Visibility = Visibility.Collapsed; return; }
        button.Content = text;
        button.Click += (_, _) => { Choice = choice; Close(); };
    }

    private void Appear()
    {
        if (FieldPart.IsVisible) { Field.Focus(); Field.SelectAll(); }
        else PrimaryButton.Focus();
        Grow(this, CardScale);
    }

    // How every card window comes
    public static void Grow(Window window, ScaleTransform card)
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        var time = TimeSpan.FromMilliseconds(180);
        var grow = new DoubleAnimation(0.97, 1, time) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        card.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        card.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        window.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time));
    }

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; Close(); }
        // As the system box: Ctrl+C takes the whole text, to paste an error into a report
        else if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control && !FieldPart.IsVisible)
        {
            e.Handled = true;
            try { Clipboard.SetText($"{Title}\n\n{Message.Text}"); }
            catch (System.Runtime.InteropServices.ExternalException) { } // another program holds the clipboard
        }
    }

    // It can be moved aside, as the system box, to see the project behind it
    private void CardDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }
}
