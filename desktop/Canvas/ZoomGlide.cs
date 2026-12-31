namespace Editor.Canvas;

// The way from one zoom to the next. Each turn of the wheel only moves the goal, and the scale follows it as a Spring.
// It works on the logarithm of the scale, so every zoom feels alike.
public sealed class ZoomGlide
{
    public const double Least = 0.05, Most = 8;
    // Half a pixel over the width of a window
    private const double Rest = 0.0002;

    private double goal, x, y, speed;

    public bool Moving { get; private set; }

    // Where the scale is going, or where it stands
    public double Goal(Camera camera) => Moving ? goal : camera.Scale;

    // The point of the window that stays in place. A new goal under way takes the speed over
    public void Aim(double scale, double x, double y)
    {
        goal = Math.Clamp(scale, Least, Most);
        (this.x, this.y) = (x, y);
        Moving = true;
    }

    // The mouse drags the field during the zoom: the point goes with it
    public void Shift(double dx, double dy) => (x, y) = (x + dx, y + dy);

    public void Stop() => (Moving, speed) = (false, 0);

    // At the goal at once
    public Camera End(Camera camera)
    {
        if (!Moving) return camera;
        Stop();
        return camera.ZoomedAt(goal, x, y);
    }

    public Camera Step(Camera camera, double milliseconds)
    {
        if (!Moving) return camera;
        (double gap, speed) = Spring.Step(Math.Log(camera.Scale / goal), speed, milliseconds);
        if (Math.Abs(gap) < Rest && Math.Abs(speed) < Rest * Spring.Pull) return End(camera);
        return camera.ZoomedAt(Math.Clamp(goal * Math.Exp(gap), Least, Most), x, y);
    }

    // The other places that move with the field, as the end of a drag under way
    public (double X, double Y) Carry(double fromX, double fromY, double factor) => (x - (x - fromX) * factor, y - (y - fromY) * factor);
}
