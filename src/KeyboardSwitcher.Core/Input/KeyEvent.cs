using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Core.Input;

/// <summary>One event of the physical keyboard, as the hook reports it. The own input of the program never becomes one.</summary>
/// <param name="Key">The place of the key. It is the default value for injected keys without a scan code.</param>
/// <param name="VirtualKey">
/// The virtual key code of Windows. It tells the function of a key, for example with and without Num Lock. Cancel (0x03),
/// which Windows reports for Ctrl+Pause, has to arrive as Pause (0x13).
/// </param>
/// <param name="IsDown">Whether the key was pressed, or repeated, and not released.</param>
/// <param name="IsRepeat">Whether the key was down already.</param>
/// <param name="Modifiers">The modifiers that the user holds, without this key itself. AltGr counts as Ctrl and Alt.</param>
/// <param name="IsAltGr">Whether the right Alt, or Ctrl and Alt together, select the third level of the layout.</param>
/// <param name="IsCapsLockOn">
/// The state of Caps Lock before this event. For keys that are held the engine follows the state itself.
/// </param>
public readonly record struct KeyEvent(
  PhysicalKey Key,
  byte VirtualKey,
  bool IsDown = true,
  bool IsRepeat = false,
  HotkeyModifiers Modifiers = HotkeyModifiers.None,
  bool IsAltGr = false,
  bool IsCapsLockOn = false)
{
  /// <summary>True if Backspace and letters mean a command now: Ctrl, Alt or Win is held.</summary>
  internal bool HasCommandModifier => (Modifiers & ~HotkeyModifiers.Shift) != 0;

  /// <summary>Hides the key: key codes must not reach a log (SEC-2).</summary>
  public override string ToString() => nameof(KeyEvent);

  internal KeyStroke ToStroke(bool isCapsLockOn) => new(
    Key,
    ((Modifiers & HotkeyModifiers.Shift) != 0 ? KeyModifiers.Shift : KeyModifiers.None)
    | (IsAltGr ? KeyModifiers.AltGr : KeyModifiers.None)
    | (isCapsLockOn ? KeyModifiers.CapsLock : KeyModifiers.None));
}
