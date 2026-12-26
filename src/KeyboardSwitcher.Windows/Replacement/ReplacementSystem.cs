using System.Runtime.CompilerServices;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Replacement;

/// <summary>The real Windows.</summary>
internal sealed class ReplacementSystem : IReplacementSystem
{
  private readonly InputSystem _input = new();
  private readonly LayoutSystem _layouts = new();

  // The normal clock of Windows ticks every 15.6 ms, and all keys of the user wait for the change of the layout, which
  // usually takes 1 ms.
  private nint _timer = Kernel32.CreateWaitableTimerEx(0, 0, Kernel32.HighResolutionTimer, Kernel32.AllTimerAccess);

  public int Send(ReadOnlySpan<User32.Input> events) =>
    events.IsEmpty ? 0 : (int)User32.SendInput((uint)events.Length, events, Unsafe.SizeOf<User32.Input>());

  public bool IsKeyDown(byte virtualKey) => _input.IsKeyDown(virtualKey);

  public bool IsCapsLockOn() => _input.IsCapsLockOn();

  public nint FindFocusedWindow() => FocusedWindow.Find();

  public bool IsInForeground(nint window) =>
    User32.GetAncestor(window, User32.RootAncestor) is not 0 and var top && top == User32.GetForegroundWindow();

  public nint GetActiveLayout(nint window) => _layouts.GetActive(window);

  public bool RequestLayout(nint window, nint layout) =>
    window != 0 && User32.PostMessage(window, User32.LayoutRequestMessage, 0, layout);

  public bool WaitForMessageLoop(nint window, TimeSpan timeout) =>
    window != 0
    && User32.SendMessageTimeout(
      window,
      User32.EmptyMessage,
      0,
      0,
      User32.AbortIfHanging,
      (uint)Math.Max(1, Math.Ceiling(timeout.TotalMilliseconds)),
      out _) != 0;

  public byte GetVirtualKey(PhysicalKey key, nint layout) => (byte)User32.MapVirtualKeyEx(
    key.IsExtended ? 0xE000u | key.ScanCode : key.ScanCode, User32.MapScanCodeToVirtualKeyEx, layout);

  public void Wait(TimeSpan time)
  {
    if (_timer != 0 && Kernel32.SetWaitableTimer(_timer, -time.Ticks, 0, 0, 0, canResume: false))
    {
      _ = Kernel32.WaitForSingleObject(_timer, Kernel32.Infinite);
    }
    else
    {
      Thread.Sleep(time);
    }
  }

  public void Dispose()
  {
    if (_timer != 0)
    {
      Kernel32.CloseHandle(_timer);
      _timer = 0;
    }
  }
}
