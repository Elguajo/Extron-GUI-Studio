using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Extron.Studio.Windows;

// Tells the canvas when the graphics card may have dropped its picture: the screen is on again after sleep, or the
// displays changed. A laptop in Modern Standby turns the screen off without the classic suspend message, so the state
// of the screen itself is asked for.
internal sealed class DisplayWake : IDisposable
{
    internal const int PowerBroadcast = 0x0218, PowerSettingChange = 0x8013;
    internal static readonly Guid SessionDisplayStatus = new("2B84C20E-AD23-4DDF-93DB-05FFBD7EFCA5");
    private const int DisplayChange = 0x007E, ActivateApp = 0x001C, ResumeAutomatic = 0x0012;

    private readonly HwndSource source;
    private readonly Action woke, changed;
    private readonly nint registration;
    private bool off;

    // woke: the screen is on again or the computer resumed; changed: the displays or the active program changed
    public DisplayWake(HwndSource source, Action woke, Action changed)
    {
        (this.source, this.woke, this.changed) = (source, woke, changed);
        source.AddHook(Hook);
        var setting = SessionDisplayStatus;
        registration = RegisterPowerSettingNotification(source.Handle, ref setting, 0);
    }

    public void Dispose()
    {
        if (registration != 0) UnregisterPowerSettingNotification(registration);
        if (!source.IsDisposed) source.RemoveHook(Hook);
    }

    private nint Hook(nint window, int message, nint wide, nint data, ref bool handled)
    {
        if (message == PowerBroadcast && wide == ResumeAutomatic) woke();
        else if (message == PowerBroadcast && wide == PowerSettingChange && data != 0)
        {
            var setting = Marshal.PtrToStructure<Setting>(data);
            if (setting.Id != SessionDisplayStatus) return 0;
            // 0 off, 1 on, 2 dimmed. Windows sends the state on registration too: only off, then on, is a wake.
            bool was = off;
            off = setting.Value == 0;
            if (was && !off) woke();
        }
        else if (message == DisplayChange || message == ActivateApp && wide != 0) changed();
        return 0;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct Setting { public Guid Id; public int Length; public int Value; }

    [DllImport("user32.dll", SetLastError = true)] private static extern nint RegisterPowerSettingNotification(nint window, ref Guid setting, int flags);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool UnregisterPowerSettingNotification(nint registration);
}
