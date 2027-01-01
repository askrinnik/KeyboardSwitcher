using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Shell;

/// <summary>
/// Takes the foreground for a menu of the tray icon and gives it back to the window in which the user worked. A click
/// on the taskbar has already taken it from there, so the window has to be remembered before.
/// </summary>
/// <remarks>It belongs to a thread with a message loop.</remarks>
public sealed class ForegroundWindow : IDisposable
{
  // VK_LBUTTON, VK_RBUTTON and VK_MBUTTON.
  private static readonly int[] MouseButtons = [1, 2, 4];

  // The shell gives it the foreground for a moment while it changes the window (assumed, not documented).
  private const string StagingClass = "ForegroundStaging";

  // Windows calls it as long as the hook exists, so the garbage collector must not remove it.
  private readonly User32.EventProcedure _procedure;
  private nint _hook;
  private nint _last;

  /// <summary>Starts to remember the window in which the user works.</summary>
  public ForegroundWindow()
  {
    _procedure = (_, _, window, _, _, _, _) => Remember(window);
    Remember(User32.GetForegroundWindow());
    _hook = User32.SetWinEventHook(
      User32.ForegroundEvent, User32.ForegroundEvent, 0, _procedure, 0, 0, User32.SkipOwnProcess);
  }

  /// <summary>
  /// Brings a window of this process to the front, so that it gets the keys and hears about a click elsewhere. Windows
  /// allows it after a click on the icon.
  /// </summary>
  public static bool Take(nint window) => User32.SetForegroundWindow(window);

  /// <summary>
  /// Lets another process bring its window to the front. Windows gives this right to the program that the user has just
  /// started, and it lasts until the next input of the user.
  /// </summary>
  /// <returns>False if this process does not have the right itself.</returns>
  public static bool PassOn(int processId) => User32.AllowSetForegroundWindow((uint)processId);

  /// <summary>Returns the window that gets the keys, or zero.</summary>
  public static nint Find() => User32.GetForegroundWindow();

  /// <summary>
  /// Whether the user has pressed a mouse button since the last call, and the mouse is not over a window of this process.
  /// It is for a menu that is not in front and so hears nothing about it.
  /// </summary>
  public static bool WasClickedElsewhere()
  {
    // All are asked, because each question clears the mark of its button.
    var isPressed = false;
    foreach (var button in MouseButtons)
    {
      isPressed |= User32.GetAsyncKeyState(button) != 0;
    }

    return isPressed && User32.GetCursorPos(out var cursor) && !IsOwn(User32.WindowFromPoint(cursor));
  }

  /// <summary>
  /// Remembers a window of this process in which the user works now. The windows of the other processes are remembered
  /// without it.
  /// </summary>
  public void Remember(nint window)
  {
    if (window != 0 && IsOfUser(NotificationArea.GetClass(window)))
    {
      _last = window;
    }
  }

  /// <summary>
  /// Hides a window of this process. If it, or another one of this process, is still in front, the last window of the
  /// user comes back; otherwise the user has chosen another window already.
  /// </summary>
  public void GiveBack(nint window)
  {
    // The first condition also excludes a window that has been closed meanwhile.
    if (User32.IsWindowVisible(_last) && !User32.IsIconic(_last) && IsOwn(User32.GetForegroundWindow()))
    {
      User32.SetForegroundWindow(_last);
    }

    User32.ShowWindow(window, User32.HideCommand);
  }

  /// <summary>Stops watching the foreground.</summary>
  public void Dispose()
  {
    if (_hook != 0)
    {
      User32.UnhookWinEvent(_hook);
      _hook = 0;
    }
  }

  private static bool IsOwn(nint window) =>
    window != 0
    && User32.GetWindowThreadProcessId(window, out var processId) != 0
    && processId == (uint)Environment.ProcessId;

  /// <summary>Whether the user can work in a window of this class. The taskbar is only the way to the menu.</summary>
  internal static bool IsOfUser(string className) =>
    className is not ("" or StagingClass) && !NotificationArea.IsTaskbar(className);
}
