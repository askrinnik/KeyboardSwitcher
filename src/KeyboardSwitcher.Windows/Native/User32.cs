using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>
/// Declarations of user32.dll. There is one class per DLL in this folder. It has only declarations; the rules for their
/// use are in the classes that call them.
/// </summary>
internal static partial class User32
{
  /// <summary>Makes <see cref="MapVirtualKeyEx"/> translate a scan code, with the prefix 0xE0, to a virtual key.</summary>
  internal const uint MapScanCodeToVirtualKeyEx = 3;

  /// <summary>
  /// Makes <see cref="ToUnicodeEx"/> leave the waiting dead key alone. All processes share it, so a call without this
  /// flag destroys the accent that the user has just typed in another program.
  /// </summary>
  internal const uint KeepKeyboardState = 4;

  [LibraryImport("user32.dll")]
  internal static partial int GetKeyboardLayoutList(int count, [Out] nint[]? layouts);

  /// <summary>Returns the layout of a thread. Zero means the thread of the caller.</summary>
  [LibraryImport("user32.dll")]
  internal static partial nint GetKeyboardLayout(uint threadId);

  [LibraryImport("user32.dll", EntryPoint = "MapVirtualKeyExW")]
  internal static partial uint MapVirtualKeyEx(uint code, uint mapType, nint layout);

  [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
  internal static partial int ToUnicodeEx(
    uint virtualKey, uint scanCode, ReadOnlySpan<byte> keyState, Span<char> buffer, int length, uint flags, nint layout);

  [LibraryImport("user32.dll")]
  internal static partial nint GetForegroundWindow();

  [LibraryImport("user32.dll")]
  internal static partial uint GetWindowThreadProcessId(nint window, out uint processId);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool GetCursorPos(out Point position);

  [LibraryImport("user32.dll")]
  internal static partial nint WindowFromPoint(Point position);

  /// <summary>Describes the windows of a thread. Zero means the thread that has the foreground.</summary>
  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool GetGUIThreadInfo(uint threadId, ref GuiThreadInfo info);

  [StructLayout(LayoutKind.Sequential)]
  internal struct GuiThreadInfo
  {
    internal uint Size;
    internal uint Flags;
    internal nint ActiveWindow;
    internal nint FocusedWindow;
    internal nint CaptureWindow;
    internal nint MenuOwnerWindow;
    internal nint MoveSizeWindow;
    internal nint CaretWindow;
    internal Rectangle Caret;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal struct Point
  {
    public int X;
    public int Y;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal struct Rectangle
  {
    internal int Left;
    internal int Top;
    internal int Right;
    internal int Bottom;
  }
}
