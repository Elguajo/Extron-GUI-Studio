namespace Editor.Core.Model;

// What a program makes its projects with: the ending of their files, the canvas sizes it offers and the numbers a device
// maker's format needs on their elements. An edition says it (docs/editions.ru.md); the program sets it once, before the
// first project. A project keeps what it was made with, so a program with another setup opens it and goes on the same way.
public sealed record ProjectSetup
{
    public static ProjectSetup Current { get; set; } = new();

    public string Extension { get; init; } = ".jilo";

    // By key, in the order they are offered. One that is not general is written with its size, for programs that do not know it.
    public IReadOnlyDictionary<string, CanvasSize> Presets { get; init; } = DocumentRules.Presets;

    public IReadOnlyList<NumberRule> Numbers { get; init; } = [];
}

// Every element of these kinds gets a number of its own as it is made: "page" is any screen, "layer" any control, the
// rest are kinds of controls. A project keeps it as "integrations": { "<integration>": { "numbers": { "<name>": [kinds] } } }.
// Label and Editable are for the program that gives them: how the number is called there, and whether a person may set it
// or it is the maker's own business. Largest: the last number the maker's format takes, by the same kinds, where it has one.
public sealed record NumberRule(string Integration, string Name, IReadOnlyList<string> Kinds, string Label = "", bool Editable = false,
    IReadOnlyDictionary<string, int>? Largest = null)
{
    // Where it stands on an element
    public string Path => $"integrations.{Integration}.ids.{Name}";
}
