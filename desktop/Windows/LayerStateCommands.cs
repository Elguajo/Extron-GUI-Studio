using System.Windows.Input;
using Extron.Studio.Core;

namespace Extron.Studio.Windows;

// Groups, the lock and hiding (05-071, 05-075, 05-076). They stand in the Layer menu itself, a line between the two.
// The session is asked for each time: every tab has its own, and the menu is made before the first one.
internal static class LayerStateCommands
{
    internal static readonly Dictionary<string, (string En, string Ru)> Texts = new()
    {
        ["GroupLayers"] = ("Group", "Сгруппировать"),
        ["UngroupLayers"] = ("Ungroup", "Разгруппировать"),
        ["UnlockAll"] = ("Unlock all", "Разблокировать всё"),
        ["ShowAll"] = ("Show all", "Показать всё"),
        ["LockLayer"] = ("Lock", "Заблокировать"),
        ["UnlockLayer"] = ("Unlock", "Разблокировать"),
        ["HideLayer"] = ("Hide", "Скрыть"),
        ["ShowLayer"] = ("Show", "Показать"),
    };

    internal static IReadOnlyList<object?> Create(Func<EditorSession?> current, Func<bool> open)
    {
        const ModifierKeys ctrl = ModifierKeys.Control, alt = ModifierKeys.Alt, shift = ModifierKeys.Shift;
        Command When(string id, Func<EditorSession, bool> can, Action<EditorSession> run, Key key, ModifierKeys modifiers, Func<string>? name = null) =>
            new(id, () => run(current()!), () => open() && can(current()!), new Shortcut(key, modifiers)) { Name = () => Loc.T(name?.Invoke() ?? id) };
        bool Picked(EditorSession session) => session.CanEdit && session.Selection is not null;

        return
        [
            When("GroupLayers", s => s.CanGroup, s => s.GroupSelection(), Key.G, ctrl),
            When("UngroupLayers", s => s.CanUngroup, s => s.UngroupSelection(), Key.G, ctrl | shift),
            null,
            When("LockLayer", Picked, s => s.Lock(s.Selected, !s.SelectionLocked), Key.D2, ctrl, () => current()?.SelectionLocked == true ? "UnlockLayer" : "LockLayer"),
            When("HideLayer", Picked, s => s.Hide(s.Selected, !s.SelectionHidden), Key.D3, ctrl, () => current()?.SelectionHidden == true ? "ShowLayer" : "HideLayer"),
            When("UnlockAll", s => s.CanUnlockAll, s => s.UnlockAll(), Key.D2, ctrl | alt),
            When("ShowAll", s => s.CanShowAll, s => s.ShowAll(), Key.D3, ctrl | alt)
        ];
    }
}
