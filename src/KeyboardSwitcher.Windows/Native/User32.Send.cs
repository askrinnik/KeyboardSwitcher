using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>The part of user32.dll for the replacement thread: sending input and changing the layout.</summary>
internal static partial class User32
{
  internal const uint KeyboardInput = 1;

  internal const uint SendExtended = 0x1;
  internal const uint SendKeyUp = 0x2;
  internal const uint SendUnicode = 0x4;

  /// <summary>Asks a window to change its layout (WM_INPUTLANGCHANGEREQUEST). The program can ignore it.</summary>
  internal const uint LayoutRequestMessage = 0x0050;

  /// <summary>
  /// Returns the number of accepted events. The events of one call are not mixed with other input. Windows does not tell
  /// if a window with higher rights ignores them.
  /// </summary>
  [LibraryImport("user32.dll", SetLastError = true)]
  internal static partial uint SendInput(uint count, ReadOnlySpan<Input> inputs, int size);

  [StructLayout(LayoutKind.Sequential)]
  internal struct Input
  {
    internal uint Kind;
    internal InputContent Content;
  }

  [StructLayout(LayoutKind.Explicit)]
  internal struct InputContent
  {
    /// <summary>Not used. It gives the structure its size.</summary>
    [FieldOffset(0)]
    internal MouseInput Mouse;

    [FieldOffset(0)]
    internal KeyInput Key;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal struct MouseInput
  {
    internal int X;
    internal int Y;
    internal uint Data;
    internal uint Flags;
    internal uint Time;
    internal nuint ExtraInfo;
  }

  /// <summary>A key event, or a character in <see cref="ScanCode"/> with <see cref="SendUnicode"/>.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal struct KeyInput
  {
    internal ushort VirtualKey;
    internal ushort ScanCode;
    internal uint Flags;
    internal uint Time;
    internal nuint ExtraInfo;
  }
}
