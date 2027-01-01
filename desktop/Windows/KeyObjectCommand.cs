using Editor.Core.Editing;

namespace Editor.Windows;

// The key object (05-136): which of the selected layers stays while the others are arranged by it
internal static class KeyObjectCommand
{
    internal static readonly Dictionary<string, (string En, string Ru)> Texts = new()
    {
        ["KeyObject"] = ("Make key object", "Сделать опорным"),
        ["ClearKeyObject"] = ("Release key object", "Снять опорный объект"),
        ["KeyObjectTip"] = ("Key object: {0}. The others are arranged by it. Click to release", "Опорный объект: {0}. Остальные выстраиваются по нему. Щелчок снимает"),
        ["KeyByClick"] = ("Click sets the key object", "Опорный объект щелчком"),
        ["KeyByClickTip"] = ("As in Illustrator. Off: a click leaves only that control selected, Alt+click sets the key object",
            "Как в Illustrator. Выключено: щелчок оставляет выбранным один контрол, опорный назначает Alt+щелчок"),
        ["FixedKey"] = ("Set or release the key object", "Назначить или снять опорный объект"),
    };

    // layer: the one it is for. The menu bar and the keys have the main one, the canvas menu what lies under the mouse. Where
    // there is a key object already the menu bar's releases it, whichever it is.
    internal static Command Create(Func<EditorSession?> current, Func<bool> open, Func<EditorSession, string?> layer)
    {
        bool Chosen() => current() is { KeyObject: { } key } session && layer(session) == key;
        return new("KeyObject", () => current()!.ToggleKeyObject(layer(current()!)!), () => open() && current()!.CanBeKeyObject(layer(current()!)))
        {
            Name = () => Loc.T(Chosen() ? "ClearKeyObject" : "KeyObject")
        };
    }
}
