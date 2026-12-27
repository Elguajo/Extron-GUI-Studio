using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Extron.Studio.Canvas;
using Extron.Studio.Windows;

// 05-066: a row of the layer list under the mouse shows its layer on the canvas, as in Figma
internal static partial class Program
{
    static void CheckRowHover(string dir)
    {
        string file = Path.Combine(dir, "RowHover.studio.json");
        File.WriteAllText(file, ReadHome());
        var window = new EditorWindow(file) { Width = 1200, Height = 800, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        try
        {
            var session = window.Session;
            AppSettings.Current.HoverOutline = true;
            window.View = new Camera(1, 0, 0);
            window.UpdateLayout();
            var list = (ItemsControl)window.FindName("LayerRows");
            const string key = "mute", other = "title";
            var rect = session.RectOf(key);
            void Move(string name, RoutedEvent what)
            {
                var item = list.ItemContainerGenerator.ContainerFromItem(list.Items.Cast<SideRow>().Single(row => row.Key == name));
                ((UIElement)VisualTreeHelper.GetChild(item, 0)).RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = what });
            }
            // Down across the top side of the layer
            bool Framed()
            {
                using var bitmap = new SkiaSharp.SKBitmap(1280, 800);
                using (var canvas = new SkiaSharp.SKCanvas(bitmap)) window.Paint(canvas);
                return Enumerable.Range(rect.Y - 2, 5).Any(y => Near(bitmap.GetPixel(rect.X + rect.Width / 3, y), "#4C8DFF"));
            }
            session.Select(null);
            string document = session.Document.Serialize();
            bool before = Framed();
            Move(key, Mouse.MouseEnterEvent);
            bool shown = Framed();
            Check(!before && shown, $"list hover: a row under the mouse frames its layer on the canvas ({before}, {shown})");
            Check(session.Selection is null && !session.CanUndo && session.Document.Serialize() == document, "list hover: it selects and changes nothing");
            AppSettings.Current.HoverOutline = false;
            bool off = Framed();
            AppSettings.Current.HoverOutline = true;
            Check(!off, "list hover: the setting of the hover outline holds for the list too");
            Move(key, Mouse.MouseLeaveEvent);
            bool left = Framed();
            Move(key, Mouse.MouseEnterEvent);
            Move(key, Mouse.MouseLeaveEvent);
            Move(other, Mouse.MouseEnterEvent);
            Check(!left && !Framed(), "list hover: the frame goes with the mouse, to the next row or away");
            Move(other, Mouse.MouseLeaveEvent);
            window.PointAt(new(rect.X + rect.Width / 2.0, rect.Y + rect.Height / 2.0));
            Check(Framed(), "list hover: the canvas still frames the layer under the mouse");
        }
        finally { AppSettings.Current.HoverOutline = true; window.Close(); }
    }
}
