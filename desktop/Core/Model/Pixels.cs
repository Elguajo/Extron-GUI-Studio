using System.Globalization;
using System.Text.Json.Nodes;

namespace Editor.Core.Model;

// Lengths on the canvas (docs/schema-4.ru.md): pixels to the hundredth. Every place and size is rounded when it is set, so
// the file, the field and the canvas hold the same number, and equal ones are equal.
public static class Pixels
{
    // Two sums of such numbers that are meant to be the same. Three gaps of 10/3 px leave 3.33, 3.34 and 3.33.
    private const double Tolerance = 0.021;
    private const double Farthest = int.MaxValue;

    public static double Round(double value) => value == Math.Floor(value) ? value : Math.Round(value, 2, MidpointRounding.AwayFromZero) + 0.0;  // + 0: no -0

    // Where the mouse puts things
    public static double ToWhole(double value) => Math.Round(value, MidpointRounding.AwayFromZero) + 0.0;

    public static bool Same(double one, double other) => Math.Abs(one - other) <= Tolerance;
    public static bool IsWhole(double value) => Math.Abs(value - Math.Round(value)) < 0.005;

    public static string Text(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    // One the editor wrote may be an int, which JsonValue does not give as a double
    internal static bool TryRead(JsonNode? node, out double value)
    {
        value = 0;
        if (node is not JsonValue number) return false;
        if (number.TryGetValue(out int whole)) value = whole;
        else if (!number.TryGetValue(out value)) return false;
        return Math.Abs(value) <= Farthest;
    }

    internal static PixelRect Read(JsonArray rect) => new(Side(rect, 0), Side(rect, 1), Side(rect, 2), Side(rect, 3));

    internal static double Side(JsonArray rect, int i) => TryRead(rect[i], out double side) ? side : throw new InvalidDataException($"A rect needs four numbers, not {rect.ToJsonString()}.");

    // Whole numbers are written as before, without a point
    internal static JsonArray Write(PixelRect rect) => new(Node(rect.X), Node(rect.Y), Node(rect.Width), Node(rect.Height));

    internal static double Checked(double value) => !(Math.Abs(value) <= Farthest) ? throw new OverflowException($"{value.ToString(CultureInfo.InvariantCulture)} pixels is too far.")
        : value;

    internal static JsonNode Node(double value) => Checked(value) == Math.Floor(value) ? JsonValue.Create((int)value) : JsonValue.Create(value);
}
