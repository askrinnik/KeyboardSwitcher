using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>Declarations for the size of the tray icon.</summary>
internal static partial class User32
{
  internal const string TaskbarClass = "Shell_TrayWnd";

  /// <summary>SM_CXSMICON: the width of a small icon, which the notification area shows.</summary>
  internal const int SmallIconWidth = 49;

  [LibraryImport("user32.dll")]
  internal static partial uint GetDpiForWindow(nint window);

  [LibraryImport("user32.dll")]
  internal static partial uint GetDpiForSystem();

  [LibraryImport("user32.dll")]
  internal static partial int GetSystemMetricsForDpi(int metric, uint dpi);
}
