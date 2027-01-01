namespace KeyboardSwitcher.Core.Settings;

/// <summary>
/// The keys that a hotkey can have. The names are written to the settings file, so they must not change. The values are
/// the virtual key codes of Windows, so that the keyboard hook needs no table.
/// </summary>
/// <remarks>
/// Windows reports Ctrl+Pause as the key Cancel (0x03). This is a detail of the hook and not of the settings: the code
/// that turns a hook event into this type maps Cancel to <see cref="Pause"/>.
/// </remarks>
public enum HotkeyKey
{
  /// <summary>No key: only modifiers were pressed.</summary>
  None = 0,

  /// <summary>The key Backspace.</summary>
  Backspace = 0x08,

  /// <summary>The key Tab.</summary>
  Tab = 0x09,

  /// <summary>The key Enter, also the one of the numeric keypad.</summary>
  Enter = 0x0D,

  /// <summary>The key Pause, also with Ctrl, when Windows calls it Cancel.</summary>
  Pause = 0x13,

  /// <summary>The key Esc.</summary>
  Escape = 0x1B,

  /// <summary>The space bar.</summary>
  Space = 0x20,

  /// <summary>The key Page Up.</summary>
  PageUp = 0x21,

  /// <summary>The key Page Down.</summary>
  PageDown = 0x22,

  /// <summary>The key End.</summary>
  End = 0x23,

  /// <summary>The key Home.</summary>
  Home = 0x24,

  /// <summary>The left arrow.</summary>
  Left = 0x25,

  /// <summary>The up arrow.</summary>
  Up = 0x26,

  /// <summary>The right arrow.</summary>
  Right = 0x27,

  /// <summary>The down arrow.</summary>
  Down = 0x28,

  /// <summary>The key Insert.</summary>
  Insert = 0x2D,

  /// <summary>The key Delete.</summary>
  Delete = 0x2E,

  /// <summary>The key 0 in the row of digits.</summary>
  Digit0 = 0x30,

  /// <summary>The key 1 in the row of digits.</summary>
  Digit1 = 0x31,

  /// <summary>The key 2 in the row of digits.</summary>
  Digit2 = 0x32,

  /// <summary>The key 3 in the row of digits.</summary>
  Digit3 = 0x33,

  /// <summary>The key 4 in the row of digits.</summary>
  Digit4 = 0x34,

  /// <summary>The key 5 in the row of digits.</summary>
  Digit5 = 0x35,

  /// <summary>The key 6 in the row of digits.</summary>
  Digit6 = 0x36,

  /// <summary>The key 7 in the row of digits.</summary>
  Digit7 = 0x37,

  /// <summary>The key 8 in the row of digits.</summary>
  Digit8 = 0x38,

  /// <summary>The key 9 in the row of digits.</summary>
  Digit9 = 0x39,

  /// <summary>The letter key A.</summary>
  A = 0x41,

  /// <summary>The letter key B.</summary>
  B = 0x42,

  /// <summary>The letter key C.</summary>
  C = 0x43,

  /// <summary>The letter key D.</summary>
  D = 0x44,

  /// <summary>The letter key E.</summary>
  E = 0x45,

  /// <summary>The letter key F.</summary>
  F = 0x46,

  /// <summary>The letter key G.</summary>
  G = 0x47,

  /// <summary>The letter key H.</summary>
  H = 0x48,

  /// <summary>The letter key I.</summary>
  I = 0x49,

  /// <summary>The letter key J.</summary>
  J = 0x4A,

  /// <summary>The letter key K.</summary>
  K = 0x4B,

  /// <summary>The letter key L.</summary>
  L = 0x4C,

  /// <summary>The letter key M.</summary>
  M = 0x4D,

  /// <summary>The letter key N.</summary>
  N = 0x4E,

  /// <summary>The letter key O.</summary>
  O = 0x4F,

  /// <summary>The letter key P.</summary>
  P = 0x50,

  /// <summary>The letter key Q.</summary>
  Q = 0x51,

  /// <summary>The letter key R.</summary>
  R = 0x52,

  /// <summary>The letter key S.</summary>
  S = 0x53,

  /// <summary>The letter key T.</summary>
  T = 0x54,

  /// <summary>The letter key U.</summary>
  U = 0x55,

  /// <summary>The letter key V.</summary>
  V = 0x56,

  /// <summary>The letter key W.</summary>
  W = 0x57,

  /// <summary>The letter key X.</summary>
  X = 0x58,

  /// <summary>The letter key Y.</summary>
  Y = 0x59,

  /// <summary>The letter key Z.</summary>
  Z = 0x5A,

  /// <summary>The key 0 of the numeric keypad, with Num Lock.</summary>
  Numpad0 = 0x60,

  /// <summary>The key 1 of the numeric keypad, with Num Lock.</summary>
  Numpad1 = 0x61,

  /// <summary>The key 2 of the numeric keypad, with Num Lock.</summary>
  Numpad2 = 0x62,

  /// <summary>The key 3 of the numeric keypad, with Num Lock.</summary>
  Numpad3 = 0x63,

  /// <summary>The key 4 of the numeric keypad, with Num Lock.</summary>
  Numpad4 = 0x64,

  /// <summary>The key 5 of the numeric keypad, with Num Lock.</summary>
  Numpad5 = 0x65,

  /// <summary>The key 6 of the numeric keypad, with Num Lock.</summary>
  Numpad6 = 0x66,

  /// <summary>The key 7 of the numeric keypad, with Num Lock.</summary>
  Numpad7 = 0x67,

  /// <summary>The key 8 of the numeric keypad, with Num Lock.</summary>
  Numpad8 = 0x68,

  /// <summary>The key 9 of the numeric keypad, with Num Lock.</summary>
  Numpad9 = 0x69,

  /// <summary>The key * of the numeric keypad.</summary>
  NumpadMultiply = 0x6A,

  /// <summary>The key + of the numeric keypad.</summary>
  NumpadAdd = 0x6B,

  /// <summary>The key - of the numeric keypad.</summary>
  NumpadSubtract = 0x6D,

  /// <summary>The decimal key of the numeric keypad, with Num Lock.</summary>
  NumpadDecimal = 0x6E,

  /// <summary>The key / of the numeric keypad.</summary>
  NumpadDivide = 0x6F,

  /// <summary>The function key F1.</summary>
  F1 = 0x70,

  /// <summary>The function key F2.</summary>
  F2 = 0x71,

  /// <summary>The function key F3.</summary>
  F3 = 0x72,

  /// <summary>The function key F4.</summary>
  F4 = 0x73,

  /// <summary>The function key F5.</summary>
  F5 = 0x74,

  /// <summary>The function key F6.</summary>
  F6 = 0x75,

  /// <summary>The function key F7.</summary>
  F7 = 0x76,

  /// <summary>The function key F8.</summary>
  F8 = 0x77,

  /// <summary>The function key F9.</summary>
  F9 = 0x78,

  /// <summary>The function key F10.</summary>
  F10 = 0x79,

  /// <summary>The function key F11.</summary>
  F11 = 0x7A,

  /// <summary>The function key F12.</summary>
  F12 = 0x7B,

  /// <summary>The function key F13.</summary>
  F13 = 0x7C,

  /// <summary>The function key F14.</summary>
  F14 = 0x7D,

  /// <summary>The function key F15.</summary>
  F15 = 0x7E,

  /// <summary>The function key F16.</summary>
  F16 = 0x7F,

  /// <summary>The function key F17.</summary>
  F17 = 0x80,

  /// <summary>The function key F18.</summary>
  F18 = 0x81,

  /// <summary>The function key F19.</summary>
  F19 = 0x82,

  /// <summary>The function key F20.</summary>
  F20 = 0x83,

  /// <summary>The function key F21.</summary>
  F21 = 0x84,

  /// <summary>The function key F22.</summary>
  F22 = 0x85,

  /// <summary>The function key F23.</summary>
  F23 = 0x86,

  /// <summary>The function key F24.</summary>
  F24 = 0x87,

  /// <summary>The key Scroll Lock.</summary>
  ScrollLock = 0x91,
}
