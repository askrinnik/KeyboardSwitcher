using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Windows.Layouts;

/// <summary>Builds the table of the characters of a layout (FR-4).</summary>
internal static class KeyTableReader
{
  private const byte MaxScanCode = 0x7F;
  private static readonly KeyStroke Space = new(new PhysicalKey(0x39));

  private static readonly KeyModifiers[] Levels =
    [KeyModifiers.None, KeyModifiers.Shift, KeyModifiers.AltGr, KeyModifiers.Shift | KeyModifiers.AltGr];

  /// <summary>Reads all keys. It takes about a millisecond.</summary>
  /// <returns>The table, or null if it cannot be read now: try again later.</returns>
  internal static KeyboardLayout? TryRead(ILayoutSystem system, nint handle)
  {
    // A dead key that waits in any program of the user changes the answers, and not only by a second character: accent
    // and letter can also become one accented letter. The space shows every case. Dead keys of the layout itself do not
    // wait, because the translation does not change the state.
    if (!IsSpaceClean(system, handle))
    {
      return null;
    }

    var mappings = new List<KeyMapping>();
    Span<char> buffer = stackalloc char[16];
    foreach (var isExtended in (ReadOnlySpan<bool>)[false, true])
    {
      for (byte scanCode = 1; scanCode <= MaxScanCode; scanCode++)
      {
        var key = new PhysicalKey(scanCode, isExtended);
        foreach (var level in Levels)
        {
          // Several units are a ligature, and a negative result is a dead key. Core wants neither.
          if (system.Translate(handle, new(key, level), buffer) == 1
            && !char.IsControl(buffer[0])
            && !char.IsSurrogate(buffer[0]))
          {
            mappings.Add(new(key, level, buffer[0]));
          }
        }
      }
    }

    // The user can press a dead key while the table is read.
    return IsSpaceClean(system, handle) ? new KeyboardLayout(mappings) : null;
  }

  private static bool IsSpaceClean(ILayoutSystem system, nint handle)
  {
    Span<char> buffer = stackalloc char[16];

    return system.Translate(handle, Space, buffer) == 1 && buffer[0] == ' ';
  }
}
