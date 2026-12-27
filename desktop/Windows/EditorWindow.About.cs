using Jilo.Studio.Core;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace Jilo.Studio.Windows;

// About Studio (05-072): over the editor as Settings, with the icon chosen there. A click on the version copies it for
// a report; Esc or a click beside it closes.
public partial class EditorWindow
{
    public bool AboutOpen => AboutLayer.Visibility == Visibility.Visible;

    // Public for the tests, which must leave the browser and the clipboard alone
    public Action<string> OpenAddress { get; set; } = address => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(address) { UseShellExecute = true })?.Dispose();
    public Action<string> PutOnClipboard { get; set; } = Clipboard.SetText;

    public void ShowAbout(bool show)
    {
        if (show == AboutOpen) return;
        if (show)
        {
            ShowVersion(copied: false);
            FillLinks(AboutCredit, Loc.T("AboutCredit"), ("PopkaStudio", Upstream));
            FillLinks(AboutLinks, "{0}  ·  {1}  ·  {2}", (Loc.T("AboutSite"), Site), ("GitHub", Repository), (Loc.T("MitLicense"), License));
        }
        ShowLayer(AboutLayer, AboutScale, show);
        if (show) AboutCard.Focus(); else if (WelcomeOpen) HomeScroll.Focus(); else Surface.Focus();
    }

    private void ShowVersion(bool copied)
    {
        AboutVersion.Text = AppVersion;
        AboutCopyIcon.Data = Glyph(copied ? "IconCheck" : "IconCopy");
        AutomationProperties.SetName(AboutCopy, Loc.Format(copied ? "Copied" : "CopyValueTip", AppVersion));
    }

    // {0} is the first link, {1} the second
    private void FillLinks(System.Windows.Controls.TextBlock block, string text, params (string Text, string Address)[] links)
    {
        block.Inlines.Clear();
        foreach (string part in System.Text.RegularExpressions.Regex.Split(text, @"(\{\d\})"))
        {
            if (part is not ['{', var digit, '}']) { block.Inlines.Add(new Run(part)); continue; }
            var (words, address) = links[digit - '0'];
            var link = new Hyperlink(new Run(words)) { Style = (Style)FindResource("TextLink") };
            link.Click += (_, _) => Browse(address);
            block.Inlines.Add(link);
        }
    }

    private void AboutCopyClick(object sender, RoutedEventArgs e)
    {
        try { PutOnClipboard(Edition.Name + " " + AppVersion); ShowVersion(copied: true); }
        catch (ExternalException) // another program holds the clipboard
        {
            ShowVersion(copied: false);
            AboutVersion.Text = Loc.T("CopyFailed");
            AutomationProperties.SetName(AboutCopy, Loc.T("CopyFailed"));
        }
        UIElementAutomationPeer.FromElement(AboutCopy)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private void AboutBackdropDown(object sender, MouseButtonEventArgs e) => ShowAbout(false);
}
