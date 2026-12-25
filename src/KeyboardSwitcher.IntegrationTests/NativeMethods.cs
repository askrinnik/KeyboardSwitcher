using System.Runtime.InteropServices;

namespace KeyboardSwitcher.IntegrationTests;

[StructLayout(LayoutKind.Explicit, Size = 40)]
internal struct NativeInput
{
  [FieldOffset(0)] public uint Type;
  [FieldOffset(8)] public ushort VirtualKey;
  [FieldOffset(10)] public ushort ScanCode;
  [FieldOffset(12)] public uint KeyFlags;
  [FieldOffset(24)] public nuint KeyExtra;
  [FieldOffset(20)] public uint MouseFlags;
  [FieldOffset(32)] public nuint MouseExtra;
}

[StructLayout(LayoutKind.Sequential)]
internal struct NativeMessage
{
  public nint Window;
  public uint Id;
  public nint WParam;
  public nint LParam;
  public uint Time;
  public int X;
  public int Y;
}

[StructLayout(LayoutKind.Sequential)]
internal struct GuiThreadInfo
{
  public int Size;
  public int Flags;
  public nint Active;
  public nint Focus;
  public nint Capture;
  public nint MenuOwner;
  public nint MoveSize;
  public nint Caret;
  public int Left;
  public int Top;
  public int Right;
  public int Bottom;
}

[StructLayout(LayoutKind.Sequential)]
internal struct RawInputDevice
{
  public ushort UsagePage;
  public ushort Usage;
  public uint Flags;
  public nint Target;
}

[StructLayout(LayoutKind.Sequential)]
internal struct NativePoint
{
  public int X;
  public int Y;
}

[StructLayout(LayoutKind.Sequential)]
internal struct NativeRect
{
  public int Left;
  public int Top;
  public int Right;
  public int Bottom;
}

[UnmanagedFunctionPointer(CallingConvention.Winapi)]
internal delegate nint HookProcedure(int code, nint wParam, nint lParam);

[UnmanagedFunctionPointer(CallingConvention.Winapi)]
internal delegate int WindowEnumerator(nint window, nint parameter);

internal static partial class NativeMethods
{
  private const string User32 = "user32.dll";

  [LibraryImport(User32, SetLastError = true)]
  internal static partial uint SendInput(uint count, [In] NativeInput[] inputs, int size);

  [LibraryImport(User32)]
  internal static partial nint GetForegroundWindow();

  [LibraryImport(User32)]
  internal static partial int SetForegroundWindow(nint window);

  [LibraryImport(User32)]
  internal static partial int BringWindowToTop(nint window);

  [LibraryImport(User32)]
  internal static partial int ShowWindow(nint window, int command);

  [LibraryImport(User32)]
  internal static partial int AttachThreadInput(uint from, uint to, int attach);

  [LibraryImport(User32)]
  internal static partial uint GetWindowThreadProcessId(nint window, out uint processId);

  [LibraryImport(User32)]
  internal static partial int GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);

  [LibraryImport(User32)]
  internal static partial nint GetKeyboardLayout(uint thread);

  [LibraryImport(User32)]
  internal static partial int GetKeyboardLayoutList(int count, [Out] nint[]? layouts);

  [LibraryImport(User32, StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
  internal static partial nint LoadKeyboardLayoutW(string id, uint flags);

  [LibraryImport(User32)]
  internal static partial int UnloadKeyboardLayout(nint layout);

  [LibraryImport(User32)]
  internal static partial uint MapVirtualKeyExW(uint code, uint kind, nint layout);

  [LibraryImport(User32)]
  internal static partial int ToUnicodeEx(uint key, uint scanCode, [In] byte[] state, [Out] ushort[] text, int size,
    uint flags, nint layout);

  [LibraryImport(User32, StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
  internal static partial nint CreateWindowExW(uint extendedStyle, string className, string title, uint style, int x,
    int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

  [LibraryImport(User32)]
  internal static partial int GetMessageW(out NativeMessage message, nint window, uint first, uint last);

  [LibraryImport(User32)]
  internal static partial int TranslateMessage(ref NativeMessage message);

  [LibraryImport(User32)]
  internal static partial nint DispatchMessageW(ref NativeMessage message);

  [LibraryImport(User32)]
  internal static partial int PostMessageW(nint window, uint id, nint wParam, nint lParam);

  [LibraryImport(User32)]
  internal static partial int PostThreadMessageW(uint thread, uint id, nint wParam, nint lParam);

  [LibraryImport(User32, EntryPoint = "SendMessageTimeoutW", StringMarshalling = StringMarshalling.Utf16)]
  internal static partial nint SendText(nint window, uint id, nint wParam, string text, uint flags, uint timeout,
    out nint result);

  [LibraryImport(User32, EntryPoint = "SendMessageTimeoutW")]
  internal static partial nint ReadText(nint window, uint id, nint wParam, [Out] ushort[] text, uint flags,
    uint timeout, out nint result);

  [LibraryImport(User32, EntryPoint = "SendMessageTimeoutW")]
  internal static partial nint SendValue(nint window, uint id, nint wParam, nint lParam, uint flags, uint timeout,
    out nint result);

  [LibraryImport(User32, SetLastError = true)]
  internal static partial nint SetWindowsHookExW(int kind, nint procedure, nint module, uint thread);

  [LibraryImport(User32)]
  internal static partial int UnhookWindowsHookEx(nint hook);

  [LibraryImport(User32)]
  internal static partial nint CallNextHookEx(nint hook, int code, nint wParam, nint lParam);

  [LibraryImport(User32, SetLastError = true)]
  internal static partial int RegisterRawInputDevices([In] RawInputDevice[] devices, uint count, uint size);

  [LibraryImport(User32)]
  internal static partial uint GetRawInputData(nint handle, uint command, [Out] byte[] data, ref uint size,
    uint headerSize);

  [LibraryImport(User32)]
  internal static partial int EnumWindows(nint procedure, nint parameter);

  [LibraryImport(User32)]
  internal static partial int IsWindowVisible(nint window);

  [LibraryImport(User32)]
  internal static partial int GetClassNameW(nint window, [Out] ushort[] name, int size);

  [LibraryImport(User32, SetLastError = true)]
  internal static partial nint OpenInputDesktop(uint flags, int inherit, uint access);

  [LibraryImport(User32)]
  internal static partial int CloseDesktop(nint desktop);

  [LibraryImport(User32)]
  internal static partial nint GetThreadDesktop(uint thread);

  [LibraryImport(User32)]
  internal static partial int GetUserObjectInformationW(nint handle, int index, out int value, int size,
    out int needed);

  [LibraryImport(User32)]
  internal static partial int GetCursorPos(out NativePoint point);

  [LibraryImport(User32)]
  internal static partial int SetCursorPos(int x, int y);

  [LibraryImport(User32)]
  internal static partial nint WindowFromPoint(NativePoint point);

  [LibraryImport(User32)]
  internal static partial nint GetAncestor(nint window, uint kind);

  [LibraryImport(User32)]
  internal static partial int GetWindowRect(nint window, out NativeRect rectangle);

  [LibraryImport("imm32.dll")]
  internal static partial nint ImmGetDefaultIMEWnd(nint window);

  [LibraryImport("kernel32.dll")]
  internal static partial uint GetCurrentThreadId();

  [LibraryImport("kernel32.dll")]
  internal static partial nint GetModuleHandleW(nint name);

  [LibraryImport("wtsapi32.dll")]
  internal static partial int WTSQuerySessionInformationW(nint server, int session, int kind, out nint buffer,
    out int size);

  [LibraryImport("wtsapi32.dll")]
  internal static partial void WTSFreeMemory(nint buffer);
}
