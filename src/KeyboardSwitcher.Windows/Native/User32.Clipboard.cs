using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>The part of user32.dll for the selection thread: the clipboard.</summary>
internal static partial class User32
{
  /// <summary>The parent of a window that only gets messages (HWND_MESSAGE).</summary>
  internal const nint MessageOnlyParent = -3;

  /// <summary>Another program reads a format that this window has promised but not written.</summary>
  internal const uint RenderFormatMessage = 0x0305;

  /// <summary>The clipboard was emptied, so the content of this window is not needed any more.</summary>
  internal const uint DestroyClipboardMessage = 0x0307;

  /// <summary>Fails while any window, also of the same program, has the clipboard open.</summary>
  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool OpenClipboard(nint window);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool CloseClipboard();

  /// <summary>Makes the window that has the clipboard open its owner.</summary>
  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool EmptyClipboard();

  /// <summary>Returns the format after another one, in the order in which they were written. Zero is the start and the end.</summary>
  [LibraryImport("user32.dll")]
  internal static partial uint EnumClipboardFormats(uint format);

  /// <summary>The handle belongs to the clipboard. The owner may have to create the data first, so this can wait for it.</summary>
  [LibraryImport("user32.dll")]
  internal static partial nint GetClipboardData(uint format);

  /// <summary>Takes the memory over if it succeeds. Without memory the data is a promise.</summary>
  [LibraryImport("user32.dll")]
  internal static partial nint SetClipboardData(uint format, nint memory);

  [LibraryImport("user32.dll", EntryPoint = "RegisterClipboardFormatW", StringMarshalling = StringMarshalling.Utf16)]
  internal static partial uint RegisterClipboardFormat(string name);

  [LibraryImport("user32.dll")]
  internal static partial uint GetClipboardSequenceNumber();

  [LibraryImport("user32.dll")]
  internal static partial nint GetClipboardOwner();

  /// <summary>Returns the window that has the clipboard open now, or zero, also if it was opened without a window.</summary>
  [LibraryImport("user32.dll")]
  internal static partial nint GetOpenClipboardWindow();
}
