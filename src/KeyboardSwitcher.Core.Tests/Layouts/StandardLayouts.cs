using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Tests.Layouts;

/// <summary>
/// The standard Russian and US layouts of Windows as test data. The file depends only on Core, so that other test
/// projects can link it.
/// </summary>
public static class StandardLayouts
{
  // The order of the keys in the strings below: number row, two letter rows with the backslash key between them,
  // bottom row, the extra key of 102-key keyboards, space.
  private static readonly byte[] MainScanCodes =
  [
    0x29, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x0C, 0x0D,
    0x10, 0x11, 0x12, 0x13, 0x14, 0x15, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x1B,
    0x2B,
    0x1E, 0x1F, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28,
    0x2C, 0x2D, 0x2E, 0x2F, 0x30, 0x31, 0x32, 0x33, 0x34, 0x35,
    0x56,
    0x39,
  ];

  // Keypad digits are included as with Num Lock on.
  private static readonly byte[] KeypadScanCodes =
    [0x37, 0x47, 0x48, 0x49, 0x4A, 0x4B, 0x4C, 0x4D, 0x4E, 0x4F, 0x50, 0x51, 0x52, 0x53];

  // The digits of the keypad have no character with Shift.
  private static readonly byte[] ShiftedKeypadScanCodes = [0x37, 0x4A, 0x4E, 0x53];

  public static IReadOnlyList<KeyMapping> EnglishMappings { get; } =
  [
    .. MapRow(MainScanCodes, KeyModifiers.None, @"`1234567890-=" + @"qwertyuiop[]" + @"\" + @"asdfghjkl;'" + @"zxcvbnm,./" + @"\" + " "),
    .. MapRow(MainScanCodes, KeyModifiers.Shift, @"~!@#$%^&*()_+" + @"QWERTYUIOP{}" + @"|" + @"ASDFGHJKL:""" + @"ZXCVBNM<>?" + @"|" + " "),
    .. MapRow(KeypadScanCodes, KeyModifiers.None, "*789-456+1230."),
    .. MapRow(ShiftedKeypadScanCodes, KeyModifiers.Shift, "*-+."),
    new(new PhysicalKey(0x35, IsExtended: true), KeyModifiers.None, '/'),
    new(new PhysicalKey(0x35, IsExtended: true), KeyModifiers.Shift, '/'),
  ];

  public static IReadOnlyList<KeyMapping> RussianMappings { get; } =
  [
    .. MapRow(MainScanCodes, KeyModifiers.None, @"ё1234567890-=" + @"йцукенгшщзхъ" + @"\" + @"фывапролджэ" + @"ячсмитьбю." + @"\" + " "),
    .. MapRow(MainScanCodes, KeyModifiers.Shift, @"Ё!""№;%:?*()_+" + @"ЙЦУКЕНГШЩЗХЪ" + @"/" + @"ФЫВАПРОЛДЖЭ" + @"ЯЧСМИТЬБЮ," + @"/" + " "),
    .. MapRow(KeypadScanCodes, KeyModifiers.None, "*789-456+1230,"),
    .. MapRow(ShiftedKeypadScanCodes, KeyModifiers.Shift, "*-+,"),
    new(new PhysicalKey(0x35, IsExtended: true), KeyModifiers.None, '/'),
    new(new PhysicalKey(0x35, IsExtended: true), KeyModifiers.Shift, '/'),
    new(new PhysicalKey(0x09), KeyModifiers.AltGr, '₽'),
  ];

  public static KeyboardLayout English { get; } = new(EnglishMappings);

  public static KeyboardLayout Russian { get; } = new(RussianMappings);

  public static WorkingLayouts Both { get; } = new(Russian, English);

  private static IEnumerable<KeyMapping> MapRow(byte[] scanCodes, KeyModifiers modifiers, string characters) =>
    scanCodes.Length == characters.Length
      ? scanCodes.Zip(characters, (code, character) => new KeyMapping(new PhysicalKey(code), modifiers, character))
      : throw new ArgumentException("Every key needs one character.", nameof(characters));
}
