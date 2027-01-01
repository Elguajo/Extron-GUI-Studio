namespace Editor.Canvas;

// Two fingers on a touchpad or the wheel of a mouse (05-135), where Windows does not say and calls both a mouse. Only the
// size tells them apart then: a wheel turns by whole notches, fingers send small parts of one every 7 to 8 ms.
// Measured on a ThinkPad's precision touchpad. A pinch comes as whole notches with Ctrl.
public sealed class WheelTurn
{
    public const int Notch = 120;
    // Of the field for one notch of the fingers, in units of the window: as far as a browser scrolls
    public const double Reach = 100;
    // In ms. Parts closer than this are one stroke, its glide after the fingers too
    private const int Stroke = 150;
    // A part that comes so soon after a notch shows that the notch was of the fingers as well
    private const int Mistaken = 25;

    private int last;
    private bool fingers, any;

    // The notch before was taken for a wheel's, and was not
    public bool Mistook { get; private set; }

    // time: the message's own, in ms, which may run over. sideways: no wheel of a mouse zooms that way
    public bool Fingers(int delta, int time, bool sideways = false)
    {
        int since = any ? unchecked(time - last) : int.MaxValue;
        bool part = delta % Notch != 0, before = fingers;
        Mistook = part && any && !before && since is >= 0 and <= Mistaken;
        fingers = part || sideways || before && since is >= 0 and <= Stroke;
        (last, any) = (time, true);
        return fingers;
    }

    // A pinch or Ctrl with the wheel: what follows begins anew
    public void Forget() => (any, fingers, Mistook) = (false, false, false);
}
