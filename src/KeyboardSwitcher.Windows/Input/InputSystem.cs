using System.Runtime.CompilerServices;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Input;

/// <summary>The real keyboard of Windows.</summary>
internal sealed class InputSystem : IInputSystem
{
  private const byte CapsLock = 0x14;
  private const ushort GenericDesktopPage = 1;
  private const ushort MouseUsage = 2;
  private const ushort KeyboardUsage = 6;

  private nint _hook;
  private nint _desktopSwitchHook;
  private nint _powerRegistration;

  /// <summary>Whether this object still has a hook. Windows does not tell if it has removed the hook.</summary>
  internal bool HasHook => _hook != 0;

  public bool IsKeyDown(byte virtualKey) => User32.GetAsyncKeyState(virtualKey) < 0;

  // The asynchronous state has no lock keys. This call brings the state of the thread up to date first.
  public bool IsCapsLockOn() => (User32.GetKeyState(CapsLock) & 1) != 0;

  public bool IsOwnWindowFocused()
  {
    var window = User32.GetForegroundWindow();
    if (window == 0)
    {
      return false;
    }

    _ = User32.GetWindowThreadProcessId(window, out var processId);
    return processId == (uint)Environment.ProcessId;
  }

  public bool IsDesktopActive() =>
    User32.GetUserObjectInformation(
      User32.GetThreadDesktop(Kernel32.GetCurrentThreadId()),
      User32.DesktopReceivesInput,
      out var isActive,
      sizeof(int),
      out _)
    && isActive != 0;

  public bool IsMouseInProgramOf(nint window) =>
    User32.GetCursorPos(out var position)
    && User32.GetWindowThreadProcessId(User32.WindowFromPoint(position), out var pointed) != 0
    && User32.GetWindowThreadProcessId(window, out var expected) != 0
    && pointed == expected;

  public bool InstallHook(User32.HookProcedure procedure)
  {
    RemoveHook();
    _hook = User32.SetWindowsHookEx(User32.LowLevelKeyboardHook, procedure, Kernel32.GetModuleHandle(0), 0);

    return _hook != 0;
  }

  public void RemoveHook()
  {
    if (_hook != 0)
    {
      // It fails if Windows has removed the hook already.
      User32.UnhookWindowsHookEx(_hook);
      _hook = 0;
    }
  }

  public bool RegisterRawInput(nint window) => RegisterRawInput(User32.RawInputSink, window);

  public void UnregisterRawInput() => RegisterRawInput(User32.RawInputRemove, 0);

  public bool RegisterSessionEvents(nint window, User32.EventProcedure onDesktopSwitch)
  {
    var areSessionsWatched = Wtsapi32.WTSRegisterSessionNotification(window, 0);
    _desktopSwitchHook = User32.SetWinEventHook(
      User32.DesktopSwitchEvent, User32.DesktopSwitchEvent, 0, onDesktopSwitch, 0, 0, 0);
    _powerRegistration = User32.RegisterSuspendResumeNotification(window, 0);

    return areSessionsWatched && _desktopSwitchHook != 0 && _powerRegistration != 0;
  }

  public void UnregisterSessionEvents(nint window)
  {
    Wtsapi32.WTSUnRegisterSessionNotification(window);
    if (_desktopSwitchHook != 0)
    {
      User32.UnhookWinEvent(_desktopSwitchHook);
      _desktopSwitchHook = 0;
    }

    if (_powerRegistration != 0)
    {
      User32.UnregisterSuspendResumeNotification(_powerRegistration);
      _powerRegistration = 0;
    }
  }

  private static bool RegisterRawInput(uint flags, nint window)
  {
    ReadOnlySpan<User32.RawInputDevice> devices =
    [
      new() { UsagePage = GenericDesktopPage, Usage = KeyboardUsage, Flags = flags, Window = window },
      new() { UsagePage = GenericDesktopPage, Usage = MouseUsage, Flags = flags, Window = window },
    ];

    return User32.RegisterRawInputDevices(
      devices, (uint)devices.Length, (uint)Unsafe.SizeOf<User32.RawInputDevice>());
  }
}
