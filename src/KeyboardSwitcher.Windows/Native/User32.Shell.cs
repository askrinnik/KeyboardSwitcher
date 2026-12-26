using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>Declarations for the tray icon and its menu.</summary>
internal static partial class User32
{
  internal const string TaskbarClass = "Shell_TrayWnd";

  /// <summary>The part of the taskbar with the icons and the clock.</summary>
  internal const string NotificationAreaClass = "TrayNotifyWnd";

  /// <summary>Leaves out the events of this process (WINEVENT_SKIPOWNPROCESS).</summary>
  internal const uint SkipOwnProcess = 2;

  internal const int HideCommand = 0;

  /// <summary>SM_CXSMICON: the width of a small icon, which the notification area shows.</summary>
  internal const int SmallIconWidth = 49;

  [LibraryImport("user32.dll")]
  internal static partial uint GetDpiForWindow(nint window);

  [LibraryImport("user32.dll")]
  internal static partial uint GetDpiForSystem();

  [LibraryImport("user32.dll")]
  internal static partial int GetSystemMetricsForDpi(int metric, uint dpi);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool SetForegroundWindow(nint window);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool ShowWindow(nint window, int command);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool IsWindowVisible(nint window);

  /// <summary>Whether a window is minimised.</summary>
  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool IsIconic(nint window);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool GetWindowRect(nint window, out Area area);

  /// <summary>RECT.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal struct Area
  {
    internal int Left;
    internal int Top;
    internal int Right;
    internal int Bottom;
  }
}
