using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Input;

/// <summary>
/// The keyboard of Windows. Tests replace it, because a real hook and real keys need the desktop of the user. Everything
/// is called on the input thread.
/// </summary>
internal interface IInputSystem
{
  /// <summary>Whether a key is down for the programs. A key that the hook has swallowed is not.</summary>
  public bool IsKeyDown(byte virtualKey);

  public bool IsCapsLockOn();

  /// <summary>Whether a window of this process has the focus. The hook gets no keys then.</summary>
  public bool IsOwnWindowFocused();

  /// <summary>Whether the input goes to the desktop of this thread, and not to the lock screen or the secure desktop.</summary>
  public bool IsDesktopActive();

  /// <summary>Whether the mouse points at a window of the program that the given window belongs to.</summary>
  public bool IsMouseInProgramOf(nint window);

  /// <summary>Removes the old hook, if there is one, and installs a new one.</summary>
  public bool InstallHook(User32.HookProcedure procedure);

  public void RemoveHook();

  /// <summary>Makes Raw Input send keys and mouse events of all programs to the window.</summary>
  public bool RegisterRawInput(nint window);

  public void UnregisterRawInput();

  /// <summary>Asks for the events of <see cref="SessionEvents"/>.</summary>
  public bool RegisterSessionEvents(nint window, User32.EventProcedure onDesktopSwitch);

  public void UnregisterSessionEvents(nint window);
}
