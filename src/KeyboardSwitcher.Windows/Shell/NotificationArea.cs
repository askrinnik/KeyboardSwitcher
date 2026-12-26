using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Shell;

/// <summary>The part of the taskbar with the small icons of running programs.</summary>
public static class NotificationArea
{
  /// <summary>
  /// Returns the width and height in pixels that an icon has there now, for example 16 at 100% and 32 at 200%. The
  /// scaling of the monitor with the taskbar counts, so the answer can change while the program runs.
  /// </summary>
  public static int GetIconSize()
  {
    var taskbar = User32.FindWindowEx(0, 0, User32.TaskbarClass, 0);

    // Without the Explorer there is no taskbar. It has its own scaling again when it comes back.
    var dpi = taskbar == 0 ? 0 : User32.GetDpiForWindow(taskbar);
    return User32.GetSystemMetricsForDpi(User32.SmallIconWidth, dpi == 0 ? User32.GetDpiForSystem() : dpi);
  }
}
