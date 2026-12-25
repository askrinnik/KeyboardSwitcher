namespace KeyboardSwitcher.Core.Layouts;

/// <summary>
/// A key by its place on the keyboard. The scan code is used because a virtual key code depends on the active layout.
/// </summary>
/// <param name="ScanCode">The scan code of set 1, from 0x01 to 0x7F. Zero means "no key".</param>
/// <param name="IsExtended">True for a key with the prefix 0xE0, for example the keypad slash.</param>
public readonly record struct PhysicalKey(byte ScanCode, bool IsExtended = false)
{
  internal const int MaxScanCode = 0x7F;

  internal bool IsValid => ScanCode is > 0 and <= MaxScanCode;

  /// <summary>True for the keypad keys that type a character.</summary>
  internal bool IsKeypad => IsExtended ? ScanCode == 0x35 : ScanCode is 0x37 or (>= 0x47 and <= 0x53);

  /// <summary>Hides the scan code: key codes must not reach a log (SEC-2).</summary>
  public override string ToString() => nameof(PhysicalKey);
}
