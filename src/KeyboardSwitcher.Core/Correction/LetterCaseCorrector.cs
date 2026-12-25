using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>
/// Finds an accidental Caps Lock or a long Shift in one finished word (FR-20 to FR-22). It allocates nothing and does
/// not know the language: the caller chooses the reading first.
/// </summary>
public static class LetterCaseCorrector
{
  // Shorter words have no typical shape: "пР" and "ПР" can be anything.
  private const int MinLetters = 3;

  /// <summary>Looks at the letter case of a word and writes the corrected word.</summary>
  /// <param name="word">The reading of the keys in the language of the word. It may have marks at its edges.</param>
  /// <param name="strokes">The keys of the word. Position N is the key of character N.</param>
  /// <param name="destination">
  /// Gets the corrected word with its marks, as long as <paramref name="word"/>. It stays untouched if the result is
  /// <see cref="LetterCaseCorrection.None"/>.
  /// </param>
  /// <exception cref="ArgumentException">
  /// The numbers of characters and keys are different, or the destination is shorter than the word.
  /// </exception>
  public static LetterCaseCorrection Correct(
    ReadOnlySpan<char> word,
    ReadOnlySpan<KeyStroke> strokes,
    Span<char> destination)
  {
    if (strokes.Length != word.Length)
    {
      throw new ArgumentException("The word and the sequence of keys have different lengths.", nameof(strokes));
    }

    if (destination.Length < word.Length)
    {
      throw new ArgumentException("The destination is shorter than the word.", nameof(destination));
    }

    var (start, end) = (0, word.Length);
    while (start < end && IsMark(word[start]))
    {
      start++;
    }

    while (end > start && IsMark(word[end - 1]))
    {
      end--;
    }

    var correction = Classify(word[start..end], strokes[start..end]);
    if (correction != LetterCaseCorrection.None)
    {
      word.CopyTo(destination);
      destination[start] = char.ToUpperInvariant(destination[start]);
      for (var i = start + 1; i < end; i++)
      {
        destination[i] = char.ToLowerInvariant(destination[i]);
      }
    }

    return correction;
  }

  private static LetterCaseCorrection Classify(ReadOnlySpan<char> letters, ReadOnlySpan<KeyStroke> strokes)
  {
    if (letters.Length < MinLetters)
    {
      return LetterCaseCorrection.None;
    }

    if (char.IsLower(letters[0]))
    {
      // Without Caps Lock from the first letter on, forms like "iOS" and "eBAY" were typed on purpose.
      return AreAllUpper(letters[1..]) && HaveAllCapsLock(strokes)
        ? LetterCaseCorrection.CapsLock
        : LetterCaseCorrection.None;
    }

    if (!AreAllUpper(letters[..2]) || !AreAllLower(letters[2..]))
    {
      return LetterCaseCorrection.None;
    }

    return letters.Length > MinLetters ? LetterCaseCorrection.LongShift
      : letters[2] == 's' ? LetterCaseCorrection.None // The plural of an abbreviation, for example "IDs".
      : LetterCaseCorrection.PossibleLongShift;
  }

  private static bool AreAllUpper(ReadOnlySpan<char> characters)
  {
    foreach (var character in characters)
    {
      if (!char.IsUpper(character))
      {
        return false;
      }
    }

    return true;
  }

  private static bool AreAllLower(ReadOnlySpan<char> characters)
  {
    foreach (var character in characters)
    {
      if (!char.IsLower(character))
      {
        return false;
      }
    }

    return true;
  }

  private static bool HaveAllCapsLock(ReadOnlySpan<KeyStroke> strokes)
  {
    foreach (var stroke in strokes)
    {
      if ((stroke.Modifiers & KeyModifiers.CapsLock) == 0)
      {
        return false;
      }
    }

    return true;
  }

  // The same marks as for the word rules. The last four share a key with a Russian letter (FR-16).
  private static bool IsMark(char character) => char.IsPunctuation(character) || character is '`' or '~' or '<' or '>';
}
