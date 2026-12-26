using System.Collections.Concurrent;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.IntegrationTests.Replacement;

/// <summary>The real keyboard. It records the keys that Windows adds by itself, for example the Ctrl of AltGr.</summary>
internal sealed class ObservedInputSystem : IInputSystem
{
  // The bit that Windows sets in the scan code of such keys.
  private const uint SimulatedFlag = 0x200;

  // Windows calls it as long as the hook exists.
  private User32.HookProcedure? _procedure;

  public InputSystem Real { get; } = new();

  public ConcurrentQueue<User32.KeyboardHookInfo> AddedKeys { get; } = [];

  public bool IsKeyDown(byte virtualKey) => Real.IsKeyDown(virtualKey);

  public bool IsCapsLockOn() => Real.IsCapsLockOn();

  public bool IsOwnWindowFocused() => Real.IsOwnWindowFocused();

  public bool IsDesktopActive() => Real.IsDesktopActive();

  public unsafe bool InstallHook(User32.HookProcedure procedure)
  {
    _procedure = (code, message, info) =>
    {
      if (code == 0 && (((User32.KeyboardHookInfo*)info)->ScanCode & SimulatedFlag) != 0)
      {
        AddedKeys.Enqueue(*(User32.KeyboardHookInfo*)info);
      }

      return procedure(code, message, info);
    };
    return Real.InstallHook(_procedure);
  }

  public void RemoveHook() => Real.RemoveHook();

  public bool RegisterRawInput(nint window) => Real.RegisterRawInput(window);

  public void UnregisterRawInput() => Real.UnregisterRawInput();

  public bool RegisterSessionEvents(nint window, User32.EventProcedure onDesktopSwitch) =>
    Real.RegisterSessionEvents(window, onDesktopSwitch);

  public void UnregisterSessionEvents(nint window) => Real.UnregisterSessionEvents(window);
}
