using System.Runtime.InteropServices;

namespace Editor.Windows;

// Asks Windows whose the wheel's message is (05-135). It names a touchpad only to a program that has said it knows
// touchpads, and calls it a mouse otherwise. The messages stay the same: WPF leaves the fingers' own ones to Windows,
// which turns them into the wheel's as before. The call came with Windows 11; without it WheelTurn goes by the size.
internal static class Touchpad
{
    private const int Mouse = 0x02, Pad = 0x10;  // IMDT_MOUSE, IMDT_TOUCHPAD
    private static bool? told;

    // On the thread of the windows, before the first of them
    public static void Tell()
    {
        if (told is not null) return;
        try { told = RegisterTouchpadCapableThread(true); }
        catch (EntryPointNotFoundException) { told = false; }
    }

    // While the message is handled. null: Windows does not say
    public static bool? Sent() => told == true && GetCurrentInputMessageSource(out var source)
        ? source.Device switch { Pad => true, Mouse => false, _ => null } : null;

    [StructLayout(LayoutKind.Sequential)] private struct Source { public int Device, Origin; }

    [DllImport("user32.dll")] private static extern bool RegisterTouchpadCapableThread(bool capable);
    [DllImport("user32.dll")] private static extern bool GetCurrentInputMessageSource(out Source source);
}
