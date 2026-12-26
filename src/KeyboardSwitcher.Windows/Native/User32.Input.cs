using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>The part of user32.dll for the input thread: hook, Raw Input, window, messages and session events.</summary>
internal static partial class User32
{
  internal const int LowLevelKeyboardHook = 13;
  internal const uint KeyUpFlag = 0x80;
  internal const uint InjectedFlag = 0x10;
  internal const uint ExtendedFlag = 0x01;

  internal const uint RawInputData = 0x10000003;
  internal const uint RawMouse = 0;
  internal const uint RawKeyboard = 1;
  internal const ushort RawKeyUp = 1;

  /// <summary>Left, right, middle and the two side buttons were pressed.</summary>
  internal const ushort RawAnyButtonDown = 0x0001 | 0x0004 | 0x0010 | 0x0040 | 0x0100;

  /// <summary>Raw Input arrives also while a window of another program has the focus.</summary>
  internal const uint RawInputSink = 0x100;
  internal const uint RawInputRemove = 0x1;

  internal const uint DesktopSwitchEvent = 0x0020;

  /// <summary>Asks whether a desktop receives the input of the user.</summary>
  internal const int DesktopReceivesInput = 6;

  internal const uint CloseMessage = 0x0010;
  internal const uint InputMessage = 0x00FF;
  internal const uint TimerMessage = 0x0113;
  internal const uint PowerMessage = 0x0218;
  internal const uint SessionMessage = 0x02B1;
  internal const uint ApplicationMessage = 0x8000;

  [UnmanagedFunctionPointer(CallingConvention.Winapi)]
  internal delegate nint HookProcedure(int code, nint message, nint info);

  [UnmanagedFunctionPointer(CallingConvention.Winapi)]
  internal delegate nint WindowProcedure(nint window, uint message, nint wParam, nint lParam);

  [UnmanagedFunctionPointer(CallingConvention.Winapi)]
  internal delegate void EventProcedure(
    nint hook, uint eventId, nint window, int objectId, int childId, uint threadId, uint time);

  [LibraryImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
  internal static partial nint SetWindowsHookEx(int kind, HookProcedure procedure, nint module, uint threadId);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool UnhookWindowsHookEx(nint hook);

  [LibraryImport("user32.dll")]
  internal static partial nint CallNextHookEx(nint hook, int code, nint message, nint info);

  /// <summary>The highest bit tells whether the key is down now, before the event that a hook is asked about.</summary>
  [LibraryImport("user32.dll")]
  internal static partial short GetAsyncKeyState(int virtualKey);

  /// <summary>The lowest bit tells whether a lock key is on.</summary>
  [LibraryImport("user32.dll")]
  internal static partial short GetKeyState(int virtualKey);

  [LibraryImport("user32.dll", SetLastError = true)]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool RegisterRawInputDevices(ReadOnlySpan<RawInputDevice> devices, uint count, uint size);

  [LibraryImport("user32.dll")]
  internal static partial uint GetRawInputData(
    nint input, uint command, out RawInput data, ref uint size, uint headerSize);

  [LibraryImport("user32.dll", EntryPoint = "RegisterClassExW", SetLastError = true)]
  internal static partial ushort RegisterClassEx(in WindowClass windowClass);

  [LibraryImport("user32.dll", EntryPoint = "UnregisterClassW")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool UnregisterClass(nint atom, nint module);

  [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", SetLastError = true)]
  internal static partial nint CreateWindowEx(
    uint extendedStyle, nint classAtom, nint title, uint style, int x, int y, int width, int height,
    nint parent, nint menu, nint module, nint parameter);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool DestroyWindow(nint window);

  [LibraryImport("user32.dll", EntryPoint = "DefWindowProcW")]
  internal static partial nint DefWindowProc(nint window, uint message, nint wParam, nint lParam);

  /// <summary>Returns zero for the message "quit" and -1 for an error.</summary>
  [LibraryImport("user32.dll", EntryPoint = "GetMessageW")]
  internal static partial int GetMessage(out Message message, nint window, uint first, uint last);

  [LibraryImport("user32.dll", EntryPoint = "DispatchMessageW")]
  internal static partial nint DispatchMessage(in Message message);

  [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool PostMessage(nint window, uint message, nint wParam, nint lParam);

  [LibraryImport("user32.dll")]
  internal static partial nuint SetTimer(nint window, nuint id, uint milliseconds, nint procedure);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool KillTimer(nint window, nuint id);

  [LibraryImport("user32.dll")]
  internal static partial nint SetWinEventHook(
    uint firstEvent, uint lastEvent, nint module, EventProcedure procedure, uint processId, uint threadId, uint flags);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool UnhookWinEvent(nint hook);

  [LibraryImport("user32.dll")]
  internal static partial nint RegisterSuspendResumeNotification(nint window, uint flags);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool UnregisterSuspendResumeNotification(nint registration);

  [LibraryImport("user32.dll")]
  internal static partial nint GetThreadDesktop(uint threadId);

  [LibraryImport("user32.dll", EntryPoint = "GetUserObjectInformationW")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool GetUserObjectInformation(
    nint handle, int index, out int value, uint size, out uint neededSize);

  /// <summary>What the hook gets (KBDLLHOOKSTRUCT).</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal struct KeyboardHookInfo
  {
    internal uint VirtualKey;
    internal uint ScanCode;
    internal uint Flags;
    internal uint Time;
    internal nuint ExtraInfo;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal struct RawInputDevice
  {
    internal ushort UsagePage;
    internal ushort Usage;
    internal uint Flags;
    internal nint Window;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal struct RawInput
  {
    internal uint Kind;
    internal uint Size;
    internal nint Device;
    internal nint WParam;
    internal RawInputContent Content;
  }

  [StructLayout(LayoutKind.Explicit)]
  internal struct RawInputContent
  {
    [FieldOffset(0)]
    internal RawMouseInfo Mouse;

    [FieldOffset(0)]
    internal RawKeyboardInfo Keyboard;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal struct RawKeyboardInfo
  {
    internal ushort ScanCode;
    internal ushort Flags;
    internal ushort Reserved;
    internal ushort VirtualKey;
    internal uint Message;
    internal uint ExtraInfo;
  }

  /// <remarks>In C the buttons are a union of 4 bytes, so they start at offset 4.</remarks>
  [StructLayout(LayoutKind.Sequential)]
  internal struct RawMouseInfo
  {
    internal ushort Flags;
    internal ushort Padding;
    internal ushort ButtonFlags;
    internal ushort ButtonData;
    internal uint RawButtons;
    internal int X;
    internal int Y;
    internal uint ExtraInfo;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal struct WindowClass
  {
    internal uint Size;
    internal uint Style;
    internal nint Procedure;
    internal int ClassExtra;
    internal int WindowExtra;
    internal nint Module;
    internal nint Icon;
    internal nint Cursor;
    internal nint Background;
    internal nint MenuName;
    internal nint Name;
    internal nint SmallIcon;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal struct Message
  {
    internal nint Window;
    internal uint Id;
    internal nint WParam;
    internal nint LParam;
    internal uint Time;
    internal int X;
    internal int Y;
    internal uint Private;
  }
}
