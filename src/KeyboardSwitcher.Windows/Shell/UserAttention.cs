using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Shell;

/// <summary>Whether a window may appear that the user has not asked for.</summary>
public static class UserAttention
{
  /// <summary>
  /// False while a program fills the whole screen, during a presentation, and in the first hour of a new account. Windows
  /// holds its own messages back then too.
  /// </summary>
  public static bool IsFree() => Shell32.SHQueryUserNotificationState(out var state) < 0 || IsFree(state);

  internal static bool IsFree(int state) => state is Shell32.AcceptsNotifications or Shell32.StoreApplication;
}
