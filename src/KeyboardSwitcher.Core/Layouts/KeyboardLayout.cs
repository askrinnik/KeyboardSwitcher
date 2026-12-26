using System.Collections.Frozen;

namespace KeyboardSwitcher.Core.Layouts;

/// <summary>An immutable table of the characters that the keys type in one layout.</summary>
public sealed class KeyboardLayout
{
  /// <summary>
  /// The reading of a key that does not type exactly one character: an unused combination, a dead key, or a key that
  /// types several UTF-16 units.
  /// </summary>
  public const char NoCharacter = '\0';

  private const int ModifierCombinations = 8;
  private const KeyModifiers AllModifiers = KeyModifiers.Shift | KeyModifiers.AltGr | KeyModifiers.CapsLock;

  private readonly char[] _characters = new char[2 * (PhysicalKey.MaxScanCode + 1) * ModifierCombinations];
  private readonly FrozenDictionary<char, KeyStroke> _strokes;

  /// <summary>Builds the table.</summary>
  /// <param name="mappings">
  /// The keys that type one character. Leave out dead keys and all other keys that <see cref="NoCharacter"/> describes.
  /// </param>
  /// <exception cref="ArgumentException">
  /// A mapping has an invalid key, Caps Lock, a control character or half of a surrogate pair, or repeats another one.
  /// </exception>
  public KeyboardLayout(IEnumerable<KeyMapping> mappings)
  {
    ArgumentNullException.ThrowIfNull(mappings);

    var entries = mappings.ToArray();
    foreach (var (key, modifiers, character) in entries)
    {
      if (!key.IsValid)
      {
        throw new ArgumentException("A mapping has a scan code outside the range 0x01 to 0x7F.", nameof(mappings));
      }

      if ((modifiers & ~(KeyModifiers.Shift | KeyModifiers.AltGr)) != 0)
      {
        throw new ArgumentException("A mapping may have only the modifiers Shift and AltGr.", nameof(mappings));
      }

      if (char.IsControl(character) || char.IsSurrogate(character))
      {
        throw new ArgumentException("A mapping has a value that is not a single visible character.", nameof(mappings));
      }

      ref var cell = ref _characters[IndexOf(key, modifiers)];
      if (cell != NoCharacter)
      {
        throw new ArgumentException("Two mappings have the same key and modifiers.", nameof(mappings));
      }

      cell = character;
      HasAltGr |= (modifiers & KeyModifiers.AltGr) != 0;
    }

    foreach (var (key, modifiers, character) in entries)
    {
      // Caps Lock acts on letters only, so the same key may obey it in one layout and ignore it in the other.
      var shifted = _characters[IndexOf(key, modifiers ^ KeyModifiers.Shift)];
      _characters[IndexOf(key, modifiers | KeyModifiers.CapsLock)] =
        char.IsLetter(character) && char.IsLetter(shifted) ? shifted : character;
    }

    // Keypad keys type the same character in most layouts, so they would hide the key that the user probably pressed.
    _strokes = entries
      .OrderBy(entry => entry.Key.IsKeypad)
      .ThenBy(entry => entry.Modifiers)
      .ThenBy(entry => entry.Key.IsExtended)
      .ThenBy(entry => entry.Key.ScanCode)
      .DistinctBy(entry => entry.Character)
      .ToFrozenDictionary(entry => entry.Character, entry => new KeyStroke(entry.Key, entry.Modifiers));
  }

  /// <summary>Whether a key types a character with AltGr. Without one, the right Alt is a usual Alt.</summary>
  public bool HasAltGr { get; }

  /// <summary>Returns the character of a key, or <see cref="NoCharacter"/>.</summary>
  public char GetCharacter(KeyStroke stroke) =>
    stroke.Key.IsValid ? _characters[IndexOf(stroke.Key, stroke.Modifiers & AllModifiers)] : NoCharacter;

  /// <summary>Tells whether a key types a letter in this layout.</summary>
  public bool IsLetter(KeyStroke stroke) => char.IsLetter(GetCharacter(stroke));

  /// <summary>
  /// Reads a sequence of keys without allocation. Position N of the result is always key N, also when that key has
  /// <see cref="NoCharacter"/>.
  /// </summary>
  /// <returns>
  /// True if every key has a character. False means that the result is not reliably the text on the screen, for example
  /// because a dead key changed the next character.
  /// </returns>
  /// <exception cref="ArgumentException">The destination is shorter than the sequence.</exception>
  public bool Read(ReadOnlySpan<KeyStroke> strokes, Span<char> destination)
  {
    if (destination.Length < strokes.Length)
    {
      throw new ArgumentException("The destination is shorter than the sequence of keys.", nameof(destination));
    }

    var isComplete = true;
    for (var i = 0; i < strokes.Length; i++)
    {
      var character = GetCharacter(strokes[i]);
      destination[i] = character;
      isComplete &= character != NoCharacter;
    }

    return isComplete;
  }

  /// <summary>
  /// Finds the key for a character. If several keys type it, the main block wins over the keypad, then fewer modifiers
  /// win, then the lower scan code. The result never has Caps Lock.
  /// </summary>
  public bool TryGetStroke(char character, out KeyStroke stroke) => _strokes.TryGetValue(character, out stroke);

  /// <summary>
  /// Finds the keys for a text. A character that this layout does not have gives the default
  /// <see cref="KeyStroke"/>, so positions stay the same.
  /// </summary>
  /// <returns>True if the layout has every character.</returns>
  /// <exception cref="ArgumentException">The destination is shorter than the text.</exception>
  public bool TryGetStrokes(ReadOnlySpan<char> text, Span<KeyStroke> destination)
  {
    if (destination.Length < text.Length)
    {
      throw new ArgumentException("The destination is shorter than the text.", nameof(destination));
    }

    var isComplete = true;
    for (var i = 0; i < text.Length; i++)
    {
      isComplete &= TryGetStroke(text[i], out destination[i]);
    }

    return isComplete;
  }

  private static int IndexOf(PhysicalKey key, KeyModifiers modifiers) =>
    (((key.IsExtended ? PhysicalKey.MaxScanCode + 1 : 0) + key.ScanCode) * ModifierCombinations) + (int)modifiers;
}
