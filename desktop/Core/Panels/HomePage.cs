using System.Globalization;

namespace Extron.Studio.Core.Panels;

public enum AgoUnit { Now, Minutes, Hours, Yesterday, Days, Date }

public enum HomeSort { Opened, Edited, Name }

// The home page (05-074): which files its search finds, how it says when a file was edited, how many cards stand in a row
public static class HomePage
{
    // Files remembered, and how many of them the menu's "Open recent" shows
    public const int Kept = 24, InMenu = 10;
    public const double CardWidth = 240, CardGap = 16;

    // The file opened now comes first, once
    public static List<string> Remember(IEnumerable<string> recent, string opened) =>
        [.. recent.Prepend(opened).Distinct(StringComparer.OrdinalIgnoreCase).Take(Kept)];

    // Every word typed has to be in the path, so a customer's folder finds its projects too. Nothing typed finds nothing.
    public static IReadOnlyList<string> Find(string typed, IEnumerable<string> files)
    {
        var words = typed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length == 0 ? [] : [.. files.Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(file => words.All(word => file.Contains(word, StringComparison.CurrentCultureIgnoreCase)))];
    }

    // The files come the last opened first. The last edited go by the clock, those without a time last. Names go as in
    // the Explorer: "Room 2" before "Room 10".
    public static IReadOnlyList<T> Arrange<T>(IEnumerable<T> files, HomeSort sort, Func<T, string> name, Func<T, DateTime?> edited) => sort switch
    {
        HomeSort.Edited => [.. files.OrderByDescending(edited)],
        HomeSort.Name => [.. files.OrderBy(name, StringComparer.Create(CultureInfo.CurrentCulture, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering))],
        _ => [.. files]
    };

    // Both in local time: "yesterday" is a day of the calendar. A file dated ahead of the clock was edited just now.
    public static (AgoUnit Unit, int Count) Ago(DateTime edited, DateTime now)
    {
        var passed = now - edited;
        if (passed < TimeSpan.FromMinutes(1)) return (AgoUnit.Now, 0);
        if (passed < TimeSpan.FromHours(1)) return (AgoUnit.Minutes, (int)passed.TotalMinutes);
        int days = (now.Date - edited.Date).Days;
        return days switch
        {
            0 => (AgoUnit.Hours, (int)passed.TotalHours),
            1 => (AgoUnit.Yesterday, 1),
            < 7 => (AgoUnit.Days, days),
            _ => (AgoUnit.Date, days)
        };
    }

    // The room includes a gap after the last card
    public static int Columns(double room) => double.IsFinite(room) ? Math.Max(1, (int)(room / (CardWidth + CardGap))) : 1;
}
