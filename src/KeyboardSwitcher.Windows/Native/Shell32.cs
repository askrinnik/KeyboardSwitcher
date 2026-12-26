using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>Declarations of shell32.dll.</summary>
internal static partial class Shell32
{
  // QUNS_ACCEPTS_NOTIFICATIONS and QUNS_APP. The last one means that an application of the store is running.
  internal const int AcceptsNotifications = 5;
  internal const int StoreApplication = 7;

  /// <summary>Tells whether a message may appear now. A negative result is an error.</summary>
  [LibraryImport("shell32.dll")]
  internal static partial int SHQueryUserNotificationState(out int state);
}
