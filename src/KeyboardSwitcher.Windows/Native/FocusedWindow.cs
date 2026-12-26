using System.Runtime.CompilerServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>Finds the window that gets the keys.</summary>
internal static class FocusedWindow
{
  /// <summary>
  /// Returns the focused window, else the foreground window, else zero, for example on the lock screen. It sends no
  /// message, so a program that hangs cannot block it.
  /// </summary>
  internal static nint Find()
  {
    var info = new User32.GuiThreadInfo { Size = (uint)Unsafe.SizeOf<User32.GuiThreadInfo>() };

    return User32.GetGUIThreadInfo(0, ref info) && info.FocusedWindow != 0
      ? info.FocusedWindow
      : User32.GetForegroundWindow();
  }
}
