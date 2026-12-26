namespace KeyboardSwitcher.Windows.Input;

/// <summary>Knows the keys with which Windows switches the layout.</summary>
/// <remarks>
/// <code>
/// Win+Space, also with Shift or Ctrl      Space, and the release of Win, which ends the choice
/// Alt+Shift, Ctrl+Shift                   either key while the other one is down; the release switches
/// the same with a digit for one layout    the release of the modifiers comes after the digit
/// ` instead of these                      an option of Windows
/// keys of Asian keyboards                 0x15 to 0x1A
/// </code>
/// It is no harm if a key is announced that switches nothing: the layout is only read more often for a moment. So the
/// options of the user are not read.
/// </remarks>
internal static class LayoutKeys
{
  private const byte Shift = 0x10;
  private const byte Ctrl = 0x11;
  private const byte Alt = 0x12;
  private const byte LeftWin = 0x5B;
  private const byte RightWin = 0x5C;

  /// <summary>
  /// Tells whether a press or a release can switch the layout. The state of the keyboard is asked only for modifiers and
  /// Space, so a letter costs nothing.
  /// </summary>
  internal static bool CanSwitch(byte virtualKey, IInputSystem system) => virtualKey switch
  {
    Shift or 0xA0 or 0xA1 => system.IsKeyDown(Alt) || system.IsKeyDown(Ctrl),
    Ctrl or Alt or (>= 0xA2 and <= 0xA5) => system.IsKeyDown(Shift),
    0x20 => system.IsKeyDown(LeftWin) || system.IsKeyDown(RightWin),
    LeftWin or RightWin => true,
    0xC0 or (>= 0x15 and <= 0x1A) => true,
    _ => false,
  };
}
