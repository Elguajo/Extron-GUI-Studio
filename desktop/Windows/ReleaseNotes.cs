using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace Editor.Windows;

// A paragraph or a point of a list. Between ** stands what is bold, the rest is plain text.
public sealed record NoteBlock(bool Point, string Text);
public sealed record NoteTopic(string Title, IReadOnlyList<NoteBlock> Blocks);

// What a version brought, for What's new (05-142). It is read from RELEASE_NOTES.md, which the build takes along, and
// shortened as the site's Changelog does (docs-site/src/lib/changelog.mjs): no pictures, links, checks and commits.
public sealed partial record ReleaseNotes(string Version, string Name, DateOnly? Date, string Lead, IReadOnlyList<NoteTopic> Topics)
{
    // The product's own file. Empty: the build has none, as an edition built in the other one's repository
    public static IReadOnlyList<ReleaseNotes> All { get; internal set; } = Load();

    // The notes of this version. A build between releases has none of its own and shows the last release.
    public static ReleaseNotes? Of(string version, IReadOnlyList<ReleaseNotes> all) =>
        all.FirstOrDefault(notes => notes.Version == version) ?? all.FirstOrDefault(notes => Number(notes.Version) == Number(version)) ??
        all.FirstOrDefault(notes => notes.Date is not null) ?? all.FirstOrDefault();

    // "0.5.4-preview" is described as 0.5.4
    private static string Number(string version) => version.Split('-')[0];

    private static IReadOnlyList<ReleaseNotes> Load()
    {
        using var file = typeof(ReleaseNotes).Assembly.GetManifestResourceStream("RELEASE_NOTES.md");
        if (file is null) return [];
        using var reader = new StreamReader(file);
        return Read(reader.ReadToEnd());
    }

    // ## 0.5.4 · Name · 2027-01-01, a lead, then ### topics. Before the release "Unreleased" stands in place of the date.
    public static IReadOnlyList<ReleaseNotes> Read(string markdown)
    {
        var all = new List<ReleaseNotes>();
        foreach (string part in Release().Split(markdown.ReplaceLineEndings("\n")).Skip(1))
        {
            string[] topics = Topic().Split(part);
            string[] first = topics[0].Split('\n', 2), heading = first[0].Split(" · ", StringSplitOptions.TrimEntries);
            if (heading.Length < 2) continue;
            DateOnly? date = DateOnly.TryParseExact(heading[^1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;
            string lead = Blocks(first.ElementAtOrDefault(1) ?? "").FirstOrDefault(block => !block.Point && !BeforeLead().IsMatch(block.Text))?.Text ?? "";
            all.Add(new(heading[0], heading[1], date, lead, [.. topics.Skip(1).Select(topic => topic.Split('\n', 2))
                .Where(topic => !LeftOut().IsMatch(topic[0].Trim()))
                .Select(topic => new NoteTopic(Plain(topic[0].Trim()), Blocks(topic.ElementAtOrDefault(1) ?? "")))
                .Where(topic => topic.Blocks.Count > 0)]));
        }
        return all;
    }

    private static List<NoteBlock> Blocks(string text)
    {
        var blocks = new List<NoteBlock>();
        foreach (string block in Fence().Replace(text, "").Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (block[0] is '|' or '<' || block.StartsWith("![", StringComparison.Ordinal) || OnlyLinks().IsMatch(block) || Checks().IsMatch(block)) continue;
            // A list, each line of it a point; a line without a mark goes on with the one before
            foreach (string line in NextPoint().Split(block))
            {
                var mark = Mark().Match(line);
                string said = Plain(LinksAtTheEnd().Replace(LineEnd().Replace(line[mark.Length..], " "), "")).Trim();
                if (said != "") blocks.Add(new(mark.Length > 0, said));
            }
        }
        return blocks;
    }

    // A link leads by its path in the repository, so only its words stay
    private static string Plain(string text) => Link().Replace(Picture().Replace(text, ""), "$1").Replace("`", "");

    private const string Links = @"\[[^\]]+\]\([^)]+\)(?: · \[[^\]]+\]\([^)]+\))*";
    [GeneratedRegex(@"^## ", RegexOptions.Multiline)] private static partial Regex Release();
    [GeneratedRegex(@"^### ", RegexOptions.Multiline)] private static partial Regex Topic();
    [GeneratedRegex(@"^(Checked for this release|(Every change|Changes) since .+)$")] private static partial Regex LeftOut();
    [GeneratedRegex(@"^(\*\*Checked\.\*\*|Still open:)")] private static partial Regex Checks();
    [GeneratedRegex(@"^(\*\*|The installer |The Windows editor was checked )")] private static partial Regex BeforeLead();
    [GeneratedRegex(@"^```.*?^```\s*$", RegexOptions.Multiline | RegexOptions.Singleline)] private static partial Regex Fence();
    [GeneratedRegex("^" + Links + @"\.?$")] private static partial Regex OnlyLinks();
    [GeneratedRegex(@"(?<=[.!?]\**) " + Links + @"\.?$")] private static partial Regex LinksAtTheEnd();
    [GeneratedRegex(@"\s*\n\s*")] private static partial Regex LineEnd();
    [GeneratedRegex(@"\n(?=\s*(?:[-*]|\d+\.) )")] private static partial Regex NextPoint();
    [GeneratedRegex(@"^\s*(?:[-*]|\d+\.) ")] private static partial Regex Mark();
    [GeneratedRegex(@"!\[[^\]]*\]\([^)]*\)")] private static partial Regex Picture();
    [GeneratedRegex(@"\[([^\]]+)\]\([^)]+\)")] private static partial Regex Link();
}
