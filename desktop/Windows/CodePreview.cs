using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Media;

namespace Extron.Studio.Windows;

// Read-only, syntax-coloured JSON. Drawing formatted text directly avoids creating and laying out a WPF Run
// for every punctuation mark whenever a different control is selected. Copy is provided by the adjacent button.
public sealed class CodePreview : FrameworkElement
{
    private static readonly Typeface Font = new(new FontFamily("Cascadia Mono, Consolas"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    // The theme's colours are CodePlain, CodeKey… The plain one stands for them all: with another theme it changes and the text is drawn again.
    private static readonly DependencyProperty InkProperty = DependencyProperty.Register("Ink", typeof(Brush), typeof(CodePreview),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    private Brush Ink(CodeKind kind) => (Brush)FindResource("Code" + kind);

    public CodePreview() => SetResourceReference(InkProperty, "CodePlain");

    private IReadOnlyList<(string Text, CodeKind Kind)> tokens = [];
    private sealed record TextLayout(string Text, double Width, double Dpi, string Theme, FormattedText Formatted);
    private readonly List<TextLayout> layouts = [];
    private const int LayoutLimit = 8;
    public string Text { get; private set; } = "";

    public void Show(string text, IReadOnlyList<(string Text, CodeKind Kind)> colors)
    {
        if (Text == text) return;
        Text = text;
        tokens = colors;
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var layout = Layout(availableSize.Width);
        return new Size(Math.Min(layout.WidthIncludingTrailingWhitespace, availableSize.Width), layout.Height);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (RenderSize.Width > 0) drawingContext.DrawText(Layout(RenderSize.Width), new Point(0, 0));
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        layouts.Clear();
        InvalidateMeasure();
        InvalidateVisual();
    }

    private FormattedText Layout(double measuredWidth)
    {
        double available = double.IsPositiveInfinity(measuredWidth) ? 100_000 : Math.Max(1, measuredWidth);
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var cached = layouts.FirstOrDefault(item => item.Text == Text && item.Width == available && item.Dpi == dpi && item.Theme == Theme.Name);
        if (cached is not null)
        {
            layouts.Remove(cached);
            layouts.Add(cached);
            return cached.Formatted;
        }
        var formatted = new FormattedText(Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Font, 11.5,
            Ink(CodeKind.Plain), null, TextFormattingMode.Display, dpi)
        {
            MaxTextWidth = available,
            LineHeight = 17,
        };
        int offset = 0;
        foreach (var (text, kind) in tokens)
        {
            if (kind != CodeKind.Plain && text.Length > 0) formatted.SetForegroundBrush(Ink(kind), offset, text.Length);
            offset += text.Length;
        }
        layouts.Add(new(Text, available, dpi, Theme.Name, formatted));
        if (layouts.Count > LayoutLimit) layouts.RemoveAt(0);
        return formatted;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new CodePeer(this);

    private sealed class CodePeer(CodePreview owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetNameCore() => owner.Text;
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;
    }
}
