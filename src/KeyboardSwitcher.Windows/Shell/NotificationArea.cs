using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Shell;

/// <summary>The part of the taskbar with the small icons of running programs.</summary>
public static class NotificationArea
{
  /// <summary>The begin of the names of all classes of Windows Forms.</summary>
  private const string FormsClass = "WindowsForms";

  /// <summary>
  /// The taskbars of the first and of the other monitors, and the small window with the hidden icons. The last name is
  /// the one of that window in older versions of Windows 11.
  /// </summary>
  private static readonly string[] Classes =
  [
    User32.TaskbarClass,
    "Shell_SecondaryTrayWnd",
    "TopLevelWindowForOverflowXamlIsland",
    "NotifyIconOverflowWindow",
  ];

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

  /// <summary>
  /// Returns the point of the screen in pixels at which the menu of an icon belongs. After a click it is the mouse. The
  /// menu key also opens it, and then the mouse can be anywhere, so it is the place of the icons.
  /// </summary>
  public static (int X, int Y) FindMenuPosition()
  {
    var hasCursor = User32.GetCursorPos(out var cursor);
    if (hasCursor && Contains(User32.WindowFromPoint(cursor)))
    {
      return (cursor.X, cursor.Y);
    }

    var taskbar = User32.FindWindowEx(0, 0, User32.TaskbarClass, 0);
    var icons = taskbar == 0 ? 0 : User32.FindWindowEx(taskbar, 0, User32.NotificationAreaClass, 0);
    return icons != 0 && User32.GetWindowRect(icons, out var area)
      ? ((area.Left + area.Right) / 2, (area.Top + area.Bottom) / 2)
      : (cursor.X, cursor.Y);
  }

  /// <summary>
  /// Makes the icons of Windows Forms that belong to this thread add themselves again. NotifyIcon ignores that Windows can
  /// refuse a new icon while the Explorer is busy after the logon, and it cannot be asked. But it adds its icon again when
  /// it hears that there is a new taskbar. If the icon is there already, Windows refuses the second one, and nothing
  /// changes.
  /// </summary>
  public static void AddIconsAgain()
  {
    var message = User32.RegisterWindowMessage("TaskbarCreated");
    var thread = Kernel32.GetCurrentThreadId();
    for (nint window = 0; (window = User32.FindWindowEx(0, window, null, 0)) != 0;)
    {
      if (User32.GetWindowThreadProcessId(window, out _) == thread
        && GetClass(window).StartsWith(FormsClass, StringComparison.Ordinal))
      {
        User32.SendMessage(window, message, 0, 0);
      }
    }
  }

  /// <summary>Whether a window is a taskbar or a part of it.</summary>
  private static bool Contains(nint window)
  {
    var topWindow = window == 0 ? 0 : User32.GetAncestor(window, User32.RootAncestor);
    return topWindow != 0 && IsTaskbar(GetClass(topWindow));
  }

  /// <summary>Whether a class is the one of a taskbar or of the window with the hidden icons.</summary>
  internal static bool IsTaskbar(string className) => Classes.Contains(className);

  /// <summary>Returns the class of a window, or an empty text if the window does not exist any more.</summary>
  internal static string GetClass(nint window)
  {
    // Windows allows 256 characters for the name of a class.
    Span<char> buffer = stackalloc char[257];
    var length = User32.GetClassName(window, buffer, buffer.Length);
    return new(buffer[..length]);
  }
}
