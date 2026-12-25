namespace KeyboardSwitcher.Core.Input;

/// <summary>The only place that gives a meaning to virtual key codes.</summary>
/// <remarks>
/// The engine asks in this order:
/// <code>
/// key up                        like its key down: passed or swallowed
/// Print Screen                  pass, the buffer stays (FR-66)
/// nothing is watched            pass: password field, mode "off", ...
/// hotkey                        swallow, manual correction (FR-30, FR-33)
/// Neutral                       pass, the buffer stays
/// with Ctrl, Alt or Win         pass, reset (FR-62), unless AltGr types a character.
///                               So Ctrl+Backspace, Shift+Ctrl+arrow and Alt with digits are here
/// Text, Enter, Tab, Backspace   buffer and decision; Shift changes only the character
/// Navigation, Other             pass, reset (FR-61). Shift+Insert is here
/// </code>
/// </remarks>
public static class KeyClassifier
{
  internal const byte CapsLock = 0x14;

  /// <summary>Returns the class of a virtual key code of Windows.</summary>
  public static KeyClass Classify(byte virtualKey) => virtualKey switch
  {
    0x08 => KeyClass.Backspace,
    0x09 => KeyClass.Tab,
    0x0D => KeyClass.Enter,
    0x2C => KeyClass.PrintScreen,

    // Shift, Ctrl and Alt in general, both Win keys, the left and the right modifiers.
    0x10 or 0x11 or 0x12 or 0x5B or 0x5C or (>= 0xA0 and <= 0xA5) => KeyClass.Neutral,

    // Caps Lock, Num Lock, Scroll Lock, sleep.
    CapsLock or 0x90 or 0x91 or 0x5F => KeyClass.Neutral,

    // Volume, media and the start of programs. 0xFF is what laptops send for keys such as the brightness.
    (>= 0xAD and <= 0xB7) or 0xFF => KeyClass.Neutral,

    // Clear is the 5 of the keypad without Num Lock. Then Page Up, Page Down, End, Home, the arrows and Delete.
    0x0C or (>= 0x21 and <= 0x28) or 0x2E => KeyClass.Navigation,

    // Space, digits, letters, keypad, and the keys whose character depends on the layout.
    0x20 or (>= 0x30 and <= 0x39) or (>= 0x41 and <= 0x5A) or (>= 0x60 and <= 0x6F) => KeyClass.Text,
    (>= 0xBA and <= 0xC2) or (>= 0xDB and <= 0xDF) or 0xE2 => KeyClass.Text,
    _ => KeyClass.Other,
  };
}
