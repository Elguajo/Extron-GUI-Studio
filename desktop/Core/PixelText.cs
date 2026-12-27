using System.Globalization;
using System.Text.RegularExpressions;

namespace Extron.Studio.Core;

// What is typed into a field of pixels (05-104): a whole number, or two of them with one sign between, as Illustrator
// takes it: 1280/4, 172+8, 100*-2. Only the number goes into the project. IDs and texts are not read here.
public static partial class PixelText
{
    [GeneratedRegex(@"^\s*([+\-−]?\d+)\s*(?:([+\-−*×/÷])\s*([+\-−]?\d+)\s*)?$")]
    private static partial Regex Pattern();

    // Throws with the reason when there is no whole number of pixels to keep
    public static int Read(string text)
    {
        if (Pattern().Match(text) is not { Success: true } typed || Number(typed.Groups[1].Value) is not { } first)
            throw new InvalidOperationException("Enter a whole number of pixels, or two with a sign between them: 1280/4.");
        if (!typed.Groups[2].Success) return (int)first;
        if (Number(typed.Groups[3].Value) is not { } second) throw TooLarge(text);
        long result;
        switch (typed.Groups[2].Value)
        {
            case "+": result = first + second; break;
            case "-" or "−": result = first - second; break;
            case "*" or "×": result = first * second; break;
            default:
                if (second == 0) throw new InvalidOperationException($"{text.Trim()}: a number cannot be divided by 0.");
                if (first % second != 0)
                {
                    decimal exact = (decimal)first / second;
                    throw new InvalidOperationException(FormattableString.Invariant(
                        $"{text.Trim()} is {exact:0.##}, not a whole number of pixels. Enter {decimal.Floor(exact):0} or {decimal.Ceiling(exact):0}."));
                }
                result = first / second;
                break;
        }
        return result is >= int.MinValue and <= int.MaxValue ? (int)result : throw TooLarge(text);
    }

    private static InvalidOperationException TooLarge(string text) => new($"{text.Trim()}: the number is too large.");

    private static long? Number(string digits) =>
        int.TryParse(digits.Replace('−', '-'), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number) ? number : null;
}
