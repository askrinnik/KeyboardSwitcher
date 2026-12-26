using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Tests.Input;

/// <summary>A keyboard without Windows. It never installs a hook, so the tests do not touch the keys of the user.</summary>
internal sealed class FakeInputSystem : IInputSystem
{
  /// <summary>The keys that are down for the programs.</summary>
  public HashSet<byte> Down { get; } = [];

  public bool IsCapsLockOn { get; set; }

  public bool IsOwnWindowFocused { get; set; }

  public bool IsDesktopActive { get; set; } = true;

  /// <summary>The window whose program is under the mouse.</summary>
  public nint PointedWindow { get; set; }

  public bool CanInstallHook { get; set; } = true;

  public bool CanRegister { get; set; } = true;

  /// <summary>The hook, or null while there is none.</summary>
  public User32.HookProcedure? Hook { get; private set; }

  public User32.EventProcedure? DesktopSwitch { get; private set; }

  public nint Window { get; private set; }

  public int Installs { get; private set; }

  /// <summary>What was started and stopped, in the order of the calls.</summary>
  public List<string> Calls { get; } = [];

  bool IInputSystem.IsKeyDown(byte virtualKey) => Down.Contains(virtualKey);

  bool IInputSystem.IsCapsLockOn() => IsCapsLockOn;

  bool IInputSystem.IsOwnWindowFocused() => IsOwnWindowFocused;

  bool IInputSystem.IsDesktopActive() => IsDesktopActive;

  bool IInputSystem.IsMouseInProgramOf(nint window) => window == PointedWindow;

  public bool InstallHook(User32.HookProcedure procedure)
  {
    Calls.Add("hook");
    Installs++;
    Hook = CanInstallHook ? procedure : null;
    return CanInstallHook;
  }

  /// <summary>Called on the input thread, for example when the program ends.</summary>
  public Action OnRemoveHook { get; set; } = () => { };

  public void RemoveHook()
  {
    OnRemoveHook();
    Calls.Add("no hook");
    Hook = null;
  }

  public bool RegisterRawInput(nint window)
  {
    Calls.Add("raw input");
    Window = window;
    return CanRegister;
  }

  public void UnregisterRawInput() => Calls.Add("no raw input");

  public bool RegisterSessionEvents(nint window, User32.EventProcedure onDesktopSwitch)
  {
    Calls.Add("session events");
    DesktopSwitch = onDesktopSwitch;
    return CanRegister;
  }

  public void UnregisterSessionEvents(nint window) => Calls.Add("no session events");
}
