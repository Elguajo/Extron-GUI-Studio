using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Extron.Studio.Windows;

// A list under the button that opens it; a second click on the button closes it. WPF closes such a list at the press and
// then gives the button its click, which would open it again. Closed comes too late to tell (a quick click is over by
// then), so the change of IsOpen itself is watched, and by the pointer's place: the list still holds the mouse, and the
// button does not know the pointer is over it.
public sealed class ButtonPopup : Popup
{
    private Button? closedBy;

    public void OpenUnder(Button button)
    {
        bool closed = closedBy == button;
        Forget();
        if (closed) return;
        PlacementTarget = button;
        IsOpen = true;
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property != IsOpenProperty || (bool)e.NewValue || PlacementTarget is not Button button) return;
        Forget();
        if (Mouse.LeftButton != MouseButtonState.Pressed || !new Rect(button.RenderSize).Contains(Mouse.GetPosition(button))) return;
        closedBy = button;
        button.MouseLeave += Left;  // let go elsewhere: no click comes, the next one opens again
    }

    private void Left(object sender, MouseEventArgs e) => Forget();

    private void Forget()
    {
        if (closedBy is not null) closedBy.MouseLeave -= Left;
        closedBy = null;
    }
}
