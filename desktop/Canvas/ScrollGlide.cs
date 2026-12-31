namespace Editor.Canvas;

// A critically damped spring: it sets off and arrives softly, takes its speed over to a new goal and never swings past it.
// It goes by the time passed, not by the frames.
internal static class Spring
{
    // In 1/ms. Nine tenths of the way are done in some 100 ms
    public const double Pull = 1 / 26.0;

    public static (double Gap, double Speed) Step(double gap, double speed, double milliseconds)
    {
        double push = speed + Pull * gap, fade = Math.Exp(-Pull * milliseconds);
        return ((gap + push * milliseconds) * fade, (speed - Pull * push * milliseconds) * fade);
    }
}

// The way of a list or a panel under the wheel (05-128), as soft as the zoom's (ZoomGlide): a notch only moves the goal,
// and the content follows it. Offsets are in units of the window.
public sealed class ScrollGlide
{
    private const double Rest = 0.25;

    private double goal, speed;
    private bool leap;

    public bool Moving { get; private set; }
    public double At { get; private set; }

    // Notches that follow one another add up: each is counted from where the content is going. Not soft: there with the next step
    public void Turn(double from, double by, double most, bool soft = true)
    {
        if (!Moving) (At, goal, speed) = (from, from, 0);
        goal = Math.Clamp(goal + by, 0, Math.Max(0, most));
        leap = !soft;
        Moving = goal != At;
    }

    // The content was counted anew under way, as a list that has met its rows' true heights: the goal goes with it
    public void Shift(double by) => (At, goal) = (At + by, goal + by);

    public void Stop() => Moving = false;

    public double Step(double milliseconds, double most)
    {
        if (!Moving) return At;
        goal = Math.Clamp(goal, 0, Math.Max(0, most));
        (double gap, speed) = leap ? (0, 0) : Spring.Step(At - goal, speed, milliseconds);
        At = goal + gap;
        if (Math.Abs(gap) < Rest && Math.Abs(speed) < Rest * Spring.Pull) (At, Moving) = (goal, false);
        return At;
    }
}
