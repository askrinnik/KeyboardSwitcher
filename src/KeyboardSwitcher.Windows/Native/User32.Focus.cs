using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>The part of user32.dll for the focus thread: events, facts about windows and waiting.</summary>
internal static partial class User32
{
  internal const uint ForegroundEvent = 0x0003;
  internal const uint ObjectFocusEvent = 0x8005;

  /// <summary>The object of an event is the content of the window, and not for example its menu.</summary>
  internal const int ClientObject = -4;

  /// <summary>Asks for the top window, without the owner of a dialog.</summary>
  internal const uint RootAncestor = 2;

  internal const int WindowStyle = -16;

  /// <summary>An edit control that hides its text (ES_PASSWORD).</summary>
  internal const int PasswordStyle = 0x20;

  /// <summary>Does nothing. A program that answers it reacts to messages.</summary>
  internal const uint EmptyMessage = 0;
  internal const uint AbortIfHanging = 0x2;

  internal const uint AllInput = 0x04FF;
  internal const uint WakeForWaitingInput = 0x4;
  internal const uint RemoveMessage = 1;

  [LibraryImport("user32.dll")]
  internal static partial nint GetAncestor(nint window, uint kind);

  [LibraryImport("user32.dll", EntryPoint = "GetClassNameW", StringMarshalling = StringMarshalling.Utf16)]
  internal static partial int GetClassName(nint window, Span<char> name, int length);

  [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
  internal static partial nint GetWindowLongPtr(nint window, int index);

  /// <summary>Finds the next child window, by its class or, without one, any. The title is always zero, because titles are not read (SEC-3).</summary>
  [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
  internal static partial nint FindWindowEx(nint parent, nint previous, string? className, nint title);

  /// <summary>Returns zero if the program does not answer in time, or with another error.</summary>
  [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW", SetLastError = true)]
  internal static partial nint SendMessageTimeout(
    nint window, uint message, nint wParam, nint lParam, uint flags, uint milliseconds, out nint result);

  /// <summary>Waits for one of the handles, a message or the end of the time.</summary>
  [LibraryImport("user32.dll")]
  internal static partial uint MsgWaitForMultipleObjectsEx(
    uint count, in nint handles, uint milliseconds, uint wakeMask, uint flags);

  [LibraryImport("user32.dll", EntryPoint = "PeekMessageW")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool PeekMessage(out Message message, nint window, uint first, uint last, uint action);
}
