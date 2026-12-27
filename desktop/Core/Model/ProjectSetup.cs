namespace Editor.Core.Model;

// What a program makes its projects with: the ending of their files, the canvas sizes it offers and the numbers a device
// maker's format needs on their elements. An edition says it (docs/editions.ru.md); the program sets it once, before the
// first project. A project keeps its size and the numbers its elements have, so a program with another setup opens it.
public sealed record ProjectSetup
{
    public static ProjectSetup Current { get; set; } = new();

    public string Extension { get; init; } = ".jilo";

    // By key, in the order they are offered. One that is not general is written with its size, for programs that do not know it.
    public IReadOnlyDictionary<string, CanvasSize> Presets { get; init; } = DocumentRules.Presets;

    public IReadOnlyList<NumberRule> Numbers { get; init; } = [];

    // null: the program makes none. One that came with a project is shown and kept all the same.
    public SpecialScreen? Special { get; init; }
}

// The one screen beside the pages and popups that a maker's device shows by itself: no link leads to it. The program says
// how it is called and what it is for; the core keeps it apart, switches it on and off and holds its name.
// Id names the program's command, the agent's operation "set<Id>" and what it reads.
public sealed record SpecialScreen(string Id, string Name, string Meaning)
{
    public string Operation => "set" + Id;
    public string Field => char.ToLowerInvariant(Id[0]) + Id[1..];
}

// Every element of these kinds gets a number of its own as it is made: "page" is any screen, "layer" any control, the
// rest are kinds of controls. The rule is the program's alone and is not written into projects, so a kind that gets a number
// in a later version gets it in the projects made before as well.
// Label and Editable are for the program that gives them: how the number is called there, and whether a person may set it
// or it is the maker's own business. Largest: the last number the maker's format takes, by the same kinds, where it has one.
public sealed record NumberRule(string Integration, string Name, IReadOnlyList<string> Kinds, string Label = "", bool Editable = false,
    IReadOnlyDictionary<string, int>? Largest = null)
{
    // Where it stands on an element
    public string Path => $"integrations.{Integration}.ids.{Name}";
}
