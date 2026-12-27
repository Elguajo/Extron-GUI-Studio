using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;

namespace Extron.Studio.Windows;

// Where cut and copied layers wait (05-075). The window has Windows' own, so they go to another tab and another Studio.
public interface ILayerClipboard
{
    // Asked whenever a menu or a bar is shown, so it does not open the clipboard
    bool HasLayers { get; }
    // null: nothing there, or another program holds it
    string? Read();
    // False: another program holds it and nothing was put there
    bool Write(string layers);
}

public sealed class WindowsLayerClipboard : ILayerClipboard
{
    private const string Format = "ExtronStudio.Layers";
    private static readonly uint id = (uint)DataFormats.GetDataFormat(Format).Id;

    [DllImport("user32.dll")] private static extern bool IsClipboardFormatAvailable(uint format);

    public bool HasLayers => IsClipboardFormatAvailable(id);

    // Bytes, which WPF hands over as they are, unlike a string of an own format
    public string? Read()
    {
        try { return Clipboard.GetDataObject()?.GetData(Format) is MemoryStream bytes ? Encoding.UTF8.GetString(bytes.ToArray()) : null; }
        catch (ExternalException) { return null; }
    }

    public bool Write(string layers)
    {
        var data = new DataObject();
        data.SetData(Format, new MemoryStream(Encoding.UTF8.GetBytes(layers)));
        try { Clipboard.SetDataObject(data, copy: true); return true; }  // copy: it outlives the window
        catch (ExternalException) { return false; }
    }
}
