using System.Globalization;
using System.Text.RegularExpressions;

namespace Editor.Core.Model;

// What is typed into a field of pixels (05-104): a number, or two of them with one sign between, as Illustrator takes it:
// 1280/4, 172+8, 15.5, 100*-2. Only the number goes into the project. Texts are not read here.
public static partial class PixelText
{
    // A point or a comma, and one or two digits after it: "1,280" is meant as a thousand by some
    [GeneratedRegex(@"^\s*([+\-−]?\d+(?:[.,]\d{1,2})?)\s*(?:([+\-−*×/÷])\s*([+\-−]?\d+(?:[.,]\d{1,2})?)\s*)?$")]
    private static partial Regex Pattern();

    // A layer's place or size, to the hundredth. Throws with the reason when there is no number.
    public static double Read(string text) => (double)Math.Round(Reckon(text, "Enter pixels with at most two decimals, or two numbers with a sign between them: 1280/4."), 2, MidpointRounding.AwayFromZero);

    // The canvas has whole pixels only
    public static int Whole(string text)
    {
        decimal exact = Reckon(text, "Enter a whole number of pixels, or two with a sign between them: 1280/4.");
        return exact == decimal.Floor(exact) ? (int)exact : throw new InvalidOperationException(FormattableString.Invariant(
            $"{text.Trim()} is {exact:0.##}, not a whole number of pixels. Enter {decimal.Floor(exact):0} or {decimal.Ceiling(exact):0}."));
    }

    private static decimal Reckon(string text, string wanted)
    {
        if (Pattern().Match(text) is not { Success: true } typed || Number(typed.Groups[1].Value) is not { } first) throw new InvalidOperationException(wanted);
        if (!typed.Groups[2].Success) return first;
        if (Number(typed.Groups[3].Value) is not { } second) throw TooLarge(text);
        decimal result = typed.Groups[2].Value switch
        {
            "+" => first + second,
            "-" or "−" => first - second,
            "*" or "×" => first * second,
            _ => second == 0 ? throw new InvalidOperationException($"{text.Trim()}: a number cannot be divided by 0.") : first / second
        };
        return result is >= int.MinValue and <= int.MaxValue ? result : throw TooLarge(text);
    }

    private static InvalidOperationException TooLarge(string text) => new($"{text.Trim()}: the number is too large.");

    private static decimal? Number(string digits) =>
        decimal.TryParse(digits.Replace('−', '-').Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal number) &&
        number is >= int.MinValue and <= int.MaxValue ? number : null;
}
