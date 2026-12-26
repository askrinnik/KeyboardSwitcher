using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>Declarations of wtsapi32.dll, the user sessions.</summary>
internal static partial class Wtsapi32
{
  /// <summary>Flag zero means only the session of this program.</summary>
  [LibraryImport("wtsapi32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool WTSRegisterSessionNotification(nint window, uint flags);

  [LibraryImport("wtsapi32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool WTSUnRegisterSessionNotification(nint window);
}
