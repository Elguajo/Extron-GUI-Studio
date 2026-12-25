using System.Windows;

namespace Extron.Studio.Windows;

// Help › Keyboard shortcuts, Ctrl+/ and the button in the status bar (05-073): every key at a glance, as in Excel for
// the web. The keys themselves are changed in Settings › Keys.
public partial class EditorWindow
{
    // Public for the tests: they show it without waiting for the answer
    public ShortcutsWindow ShortcutsWindow() => new(this, () => ShortcutList.Read(keymap, mainMenu), keymap, UseOwnKeys);

    private void ShowShortcuts()
    {
        var window = ShortcutsWindow();
        Dialog.ShowOver(this, window);
        if (window.Change) OpenKeys();
    }

    private void StatusKeysClick(object sender, RoutedEventArgs e) => RunFromMenu(commands["KeysCommand"]);

    // Off: the usual keys work and the user's own wait
    public void UseOwnKeys(bool own)
    {
        if (own == keymap.Own) return;
        settings.OwnKeys = own;
        ChangeKeys(() => keymap.Own = own);
    }
}
