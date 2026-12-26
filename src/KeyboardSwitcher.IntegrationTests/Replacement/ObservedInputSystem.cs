using System.Collections.Concurrent;
using System.Diagnostics;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Replacement;

namespace KeyboardSwitcher.IntegrationTests.Replacement;

/// <summary>The real keyboard. It records the keys that Windows adds by itself, for example the Ctrl of AltGr.</summary>
internal sealed class ObservedInputSystem : IInputSystem
{
  // The bit that Windows sets in the scan code of such keys.
  private const uint SimulatedFlag = 0x200;

  // Windows calls it as long as the hook exists.
  private User32.HookProcedure? _procedure;

  // Only the thread of the hook uses it.
  private bool _wasPressHeld;

  public InputSystem Real { get; } = new();

  public ConcurrentQueue<User32.KeyboardHookInfo> AddedKeys { get; } = [];

  /// <summary>
  /// The time in the hook for each key event of the test, in milliseconds. The way to the next hook of Windows is in it.
  /// </summary>
  public ConcurrentQueue<(HookEventKind Kind, double Time)> Times { get; } = [];

  /// <summary>Tells the added keys. A missing Ctrl of AltGr means that Windows still followed the old layout.</summary>
  public string DescribeAddedKeys() => string.Join(", ", AddedKeys.Select(key =>
    $"{(key.VirtualKey == ModifierKeys.LeftCtrl ? "left Ctrl" : "another key")} "
    + $"{((key.Flags & User32.KeyUpFlag) == 0 ? "down" : "up")}, "
    + $"injected {(key.Flags & User32.InjectedFlag) != 0}, marker {key.ExtraInfo == OwnInput.Marker}"));

  public bool IsKeyDown(byte virtualKey) => Real.IsKeyDown(virtualKey);

  public bool IsCapsLockOn() => Real.IsCapsLockOn();

  public bool IsOwnWindowFocused() => Real.IsOwnWindowFocused();

  public bool IsDesktopActive() => Real.IsDesktopActive();

  public bool IsMouseInProgramOf(nint window) => Real.IsMouseInProgramOf(window);

  public unsafe bool InstallHook(User32.HookProcedure procedure)
  {
    _procedure = (code, message, info) =>
    {
      if (code == 0 && (((User32.KeyboardHookInfo*)info)->ScanCode & SimulatedFlag) != 0)
      {
        AddedKeys.Enqueue(*(User32.KeyboardHookInfo*)info);
      }

      var start = Stopwatch.GetTimestamp();
      var result = procedure(code, message, info);
      var time = Stopwatch.GetElapsedTime(start);
      if (code == 0 && !OwnInput.Is(*(User32.KeyboardHookInfo*)info))
      {
        Times.Enqueue((Classify(*(User32.KeyboardHookInfo*)info, isHeld: result != 0), time.TotalMilliseconds));
      }

      return result;
    };
    return Real.InstallHook(_procedure);
  }

  private HookEventKind Classify(in User32.KeyboardHookInfo info, bool isHeld)
  {
    if ((info.Flags & User32.KeyUpFlag) != 0)
    {
      return HookEventKind.Release;
    }

    // The key that starts a correction is held too, but it is decided and not only put into the queue.
    var isQueued = isHeld && _wasPressHeld;
    _wasPressHeld = isHeld;
    return isQueued ? HookEventKind.Queued
      : info.VirtualKey == ' ' ? HookEventKind.Boundary
      : HookEventKind.Letter;
  }

  public void RemoveHook() => Real.RemoveHook();

  public bool RegisterRawInput(nint window) => Real.RegisterRawInput(window);

  public void UnregisterRawInput() => Real.UnregisterRawInput();

  public bool RegisterSessionEvents(nint window, User32.EventProcedure onDesktopSwitch) =>
    Real.RegisterSessionEvents(window, onDesktopSwitch);

  public void UnregisterSessionEvents(nint window) => Real.UnregisterSessionEvents(window);
}
