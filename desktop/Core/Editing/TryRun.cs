using Editor.Core.Model;

namespace Editor.Core.Editing;

// One run of Try (05-008, step 9): the page and popup shown, the control under the finger and the slider positions.
// It gets the screens and the links and nothing else, so it cannot reach the document, the history, the mode or the
// selection. Every run starts anew; leaving Try drops it.
public sealed class TryRun
{
    // Where a slider stands until a finger moves it, 0–1
    public const double Untouched = 0.5;

    private readonly IReadOnlyList<ScreenView> screens;
    private readonly BehaviorGraph.PreviewSession? links;
    private readonly string start;
    private readonly Dictionary<string, double> sliders = new(StringComparer.Ordinal);

    // A document with broken links does not start, as BehaviorGraph requires.
    public TryRun(IReadOnlyList<ScreenView> screens, BehaviorGraph? behavior, string start)
    {
        this.screens = screens;
        this.start = start;
        links = behavior?.StartPreview(start);
    }

    public string Page => links?.Page ?? start;
    public string? Popup => links?.Popup;
    public string? Pressed { get; private set; }

    public double SliderValue(string key) => sliders.GetValueOrDefault(key, Untouched);

    // A finger down at panel coordinates: a button goes Pressed and runs its Press links, a slider takes the value.
    public void Press(double x, double y)
    {
        foreach (var screen in Stack())
        {
            if (EditorSession.HitTest(screen, x, y) is not { } key) continue;
            var layer = Layer(key)!;
            var kind = ControlCatalog.Find(layer.Kind);
            if (kind is { RunsLinks: true })
            {
                Pressed = key;
                Dispatch(key, ControlEvent.Press);
            }
            else if (kind is { SetsValue: true })
            {
                Pressed = key;
                SetSlider(layer, x, y);
            }
            break;
        }
    }

    // True when the finger holds a slider, which follows it
    public bool Move(double x, double y)
    {
        if (Layer(Pressed) is not { } layer || ControlCatalog.Find(layer.Kind) is not { SetsValue: true }) return false;
        SetSlider(layer, x, y);
        return true;
    }

    public void Release()
    {
        if (Pressed is { } key && ControlCatalog.RunsLinks(Layer(key)?.Kind)) Dispatch(key, ControlEvent.Release);
        Pressed = null;
    }

    // From the front: the popup over the page.
    private IEnumerable<ScreenView> Stack()
    {
        if (Popup is { } popup) yield return Screen(popup);
        yield return Screen(Page);
    }

    private ScreenView Screen(string key) => screens.First(screen => screen.Key == key);

    private LayerView? Layer(string? key) => key is null ? null : screens.SelectMany(screen => screen.Layers).FirstOrDefault(layer => layer.Key == key);

    private void SetSlider(LayerView layer, double x, double y)
    {
        string orientation = layer.Data["orientation"]?.GetValue<string>() ?? "left-to-right";
        double t = orientation switch
        {
            "right-to-left" => 1 - (x - layer.X) / layer.Width,
            "bottom-to-top" => 1 - (y - layer.Y) / layer.Height,
            "top-to-bottom" => (y - layer.Y) / layer.Height,
            _ => (x - layer.X) / layer.Width
        };
        sliders[layer.Key] = Math.Clamp(t, 0, 1);
    }

    // A button that opened another page is no longer under the finger.
    private void Dispatch(string key, ControlEvent trigger)
    {
        string page = Page;
        if (links?.Dispatch(key, trigger) == true && Page != page) Pressed = null;
    }
}
