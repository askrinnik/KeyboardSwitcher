using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Tests.Layouts;

/// <summary>Declarations that only the tests need.</summary>
internal static partial class TestNative
{
  /// <summary>Changes the keyboard list of the user, see <see cref="WindowsLayouts"/>.</summary>
  [LibraryImport("user32.dll", EntryPoint = "LoadKeyboardLayoutW", StringMarshalling = StringMarshalling.Utf16)]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  internal static partial nint LoadKeyboardLayout(string id, uint flags);

  /// <summary>Changes the keyboard list of the user too.</summary>
  [LibraryImport("user32.dll")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool UnloadKeyboardLayout(nint layout);

  [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16)]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  internal static partial nint CreateWindowEx(
    uint extendedStyle, string className, string? title, uint style, int x, int y, int width, int height,
    nint parent, nint menu, nint instance, nint parameter);

  [LibraryImport("user32.dll")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool DestroyWindow(nint window);

  /// <summary>Selects text in an edit control.</summary>
  [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  internal static partial nint SendMessage(nint window, uint message, nint wParam, nint lParam);

  /// <summary>Tells the listeners about an event. It changes nothing.</summary>
  [LibraryImport("user32.dll")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  internal static partial void NotifyWinEvent(uint eventId, nint window, int objectId, int childId);
}
