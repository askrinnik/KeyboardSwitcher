namespace KeyboardSwitcher.Windows.Input;

/// <summary>Reads a key message of an own window in the same way as the hook reads the keys of the other programs.</summary>
public static class PressedKey
{
  /// <summary>
  /// Returns the virtual key code that a hotkey needs. With Ctrl, Windows reports other codes for Pause, Scroll Lock and
  /// Num Lock.
  /// </summary>
  /// <param name="virtualKey">The code in the message.</param>
  /// <param name="details">The second parameter of the message, with the scan code.</param>
  public static byte Read(byte virtualKey, nint details) => KeyTranslator.GetVirtualKey(
    virtualKey, scanCode: unchecked((byte)(details >> 16)), isExtended: ((details >> 24) & 1) != 0);
}
