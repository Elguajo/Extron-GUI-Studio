using System.Windows;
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
        foreach (var key in new[] { "Panel", "Panel3", "Line2", "Accent" })
            Resources[key] = owner.FindResource(key);
        Resources["Text"] = owner.Foreground;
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
        string? secondary = null, string? cancel = null)
    {
        var dialog = new Dialog(owner, title, message, primary, secondary, cancel);
        // The window behind dims, as under Settings
        var root = owner.Content as Grid;
        var shade = new Border { Background = new SolidColorBrush(Color.FromArgb(0x61, 0x0A, 0x0A, 0x0C)) };
        Grid.SetRowSpan(shade, Math.Max(1, root?.RowDefinitions.Count ?? 1));
        root?.Children.Add(shade);
        try { dialog.ShowDialog(); }
        finally { root?.Children.Remove(shade); }
        return dialog.Choice;
    }

    private void Setup(Button button, string? text, DialogChoice choice)
    {
        if (text is null) { button.Visibility = Visibility.Collapsed; return; }
        button.Content = text;
        button.Click += (_, _) => { Choice = choice; Close(); };
    }

    private void Appear()
    {
        PrimaryButton.Focus();
        if (!SystemParameters.ClientAreaAnimation) return;
        var time = TimeSpan.FromMilliseconds(180);
        var grow = new DoubleAnimation(0.97, 1, time) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time));
    }

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; Close(); }
        // As the system box: Ctrl+C takes the whole text, to paste an error into a report
        else if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control)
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
