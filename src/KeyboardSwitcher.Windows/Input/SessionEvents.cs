using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Input;

/// <summary>Knows the events after which the keyboard was, or may have been, in other hands (SEC-5).</summary>
/// <remarks>
/// <code>
/// WTSRegisterSessionNotification       lock, unlock, fast user switching, remote desktop
/// EVENT_SYSTEM_DESKTOPSWITCH           UAC and Ctrl+Alt+Delete, which do not lock the session, and the screen saver
/// RegisterSuspendResumeNotification    sleep; also with Modern Standby, where Windows sends no general broadcast
/// </code>
/// The start and the end of such a time are handled the same way, so an event that comes twice or not at all does no
/// harm.
/// </remarks>
internal static class SessionEvents
{
  /// <summary>Tells whether a window message is such an event.</summary>
  internal static bool IsInterruption(uint message, nint wParam) => (message, (int)wParam) switch
  {
    // Connected and disconnected, at the computer or remotely.
    (User32.SessionMessage, >= 1 and <= 4) => true,

    // Locked and unlocked.
    (User32.SessionMessage, 7 or 8) => true,

    // Suspend, resume by the user, resume in any case.
    (User32.PowerMessage, 0x4 or 0x7 or 0x12) => true,
    _ => false,
  };
}
