using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>
/// Recognises text that is probably no usual word: addresses, paths, words with digits, identifiers and abbreviations
/// (FR-17).
/// </summary>
internal static class ProtectedText
{
  // Longer words in capitals are usually shouted words. Nearly all longer abbreviations are not Russian words when their
  // keys are read in Russian, so the usual decision keeps them.
  private const int MaxAbbreviationLetters = 5;

  // The margin alone proves nothing: "vtx" against "меч" has a margin of 25. What counts is how often random letters
  // are the keys of a known word of the other language. Measured for Latin letters: 12.3% with three letters, 1.7% with
  // four, 0.16% with five.
  private const int MinProofLetters = 4;

  // Three letters are enough for a listed term, and for one of the most frequent words, such as "что" or "the". Only
  // 0.2% of random letters give a word with this frequency.
  private const int MinFrequentLetters = 3;
  private const double FrequentWord = 13.5;

  // Marks that stand before a part of an address, a path, an identifier, an option or a variable.
  private const string MarksBefore = @"/\@_#%&?!-";

  // Few marks tell something here. "/", "?" and "&" are the keys of the Russian ".", "," and "?", so they stand after
  // every sentence that was typed in the wrong layout.
  private const string MarksAfter = @"\@_%(";

  // Marks that also join usual words, for example "и/или" and "кое-что".
  private const string MarksBetweenWords = "/-_";

  /// <summary>Tells whether the word needs a proof before its layout is changed.</summary>
  /// <param name="typed">The word as typed.</param>
  /// <param name="other">The other reading of the keys.</param>
  /// <param name="keys">The keys of the word.</param>
  /// <param name="active">The language of the active layout.</param>
  /// <param name="surroundings">What touches the word.</param>
  /// <param name="phrase">The previous words.</param>
  public static bool IsProtected(
    ReadOnlySpan<char> typed,
    ReadOnlySpan<char> other,
    ReadOnlySpan<KeyStroke> keys,
    Language active,
    WordSurroundings surroundings,
    PhraseContext phrase) =>
    IsJoined(active, surroundings)
    || HasTechnicalShape(typed, other, active)
    || (IsAbbreviation(typed, keys) && !(phrase.IsInCapitals && phrase.Language != active));

  /// <summary>
  /// Tells whether the word is a part of an address, a path or an identifier because of the marks that touch it. Only
  /// text in the English layout can be one. In the Russian layout the same keys type usual text: the dot before a word
  /// is the key of the slash.
  /// </summary>
  public static bool IsJoined(Language active, WordSurroundings surroundings)
  {
    if (active != Language.English)
    {
      return false;
    }

    // After a Russian word the mark belongs to Russian text. This is the text on the screen and not the probable
    // language, because "b/" in a path also looks like the Russian "и".
    var isBetweenWords = surroundings.JoinedLayout == Language.Russian && MarksBetweenWords.Contains(surroundings.Before);
    return MarksAfter.Contains(surroundings.After) || (MarksBefore.Contains(surroundings.Before) && !isBetweenWords);
  }

  /// <summary>
  /// Tells whether the other reading proves that the layout was wrong: it consists of known words, and one of them is
  /// too long or too frequent to be there by chance.
  /// </summary>
  public static bool IsProof(ReadOnlySpan<char> reading, WordList words)
  {
    var isProof = false;
    for (var i = 0; i < reading.Length;)
    {
      var length = LanguageDetector.GetWordLength(reading[i..]);
      if (length > 0 && !AreKnown(reading.Slice(i, length), words, ref isProof))
      {
        return false;
      }

      i += Math.Max(1, length);
    }

    return isProof;
  }

  private static bool AreKnown(ReadOnlySpan<char> letters, WordList words, ref bool isProof)
  {
    if (IsKnown(letters, words, ref isProof))
    {
      return true;
    }

    // An identifier such as "camelCase" is known if its parts are.
    var start = 0;
    for (var i = 1; i < letters.Length; i++)
    {
      if (IsCamelCaseAt(letters, i))
      {
        if (!IsKnown(letters[start..i], words, ref isProof))
        {
          return false;
        }

        start = i;
      }
    }

    return start > 0 && IsKnown(letters[start..], words, ref isProof);
  }

  private static bool IsKnown(ReadOnlySpan<char> word, WordList words, ref bool isProof)
  {
    var isKnown = words.TryGetWord(word, out var info);
    var isFrequent = info.IsTechnicalTerm || info.LogFrequency >= FrequentWord;
    isProof |= isKnown && word.Length >= (isFrequent ? MinFrequentLetters : MinProofLetters);

    return isKnown;
  }

  private static bool HasTechnicalShape(ReadOnlySpan<char> typed, ReadOnlySpan<char> other, Language active)
  {
    for (var i = 0; i < typed.Length; i++)
    {
      // In the Russian layout the dot ends a word.
      var isDotBeforeLetter = active == Language.English
        && typed[i] == '.' && i + 1 < typed.Length && char.IsLetter(typed[i + 1]);

      // The quotation mark after a word is the key of the capital "Э".
      var isCamelCase = i > 0 && IsCamelCaseAt(typed, i) && char.IsLetter(other[i]);
      if (char.IsDigit(typed[i]) || isDotBeforeLetter || isCamelCase)
      {
        return true;
      }
    }

    return false;
  }

  private static bool IsAbbreviation(ReadOnlySpan<char> typed, ReadOnlySpan<KeyStroke> keys)
  {
    var letters = 0;
    for (var i = 0; i < typed.Length; i++)
    {
      if (char.IsLetter(typed[i]))
      {
        letters++;
        if (!char.IsUpper(typed[i]) || (keys[i].Modifiers & KeyModifiers.CapsLock) != 0)
        {
          return false;
        }
      }
    }

    return letters is > 1 and <= MaxAbbreviationLetters;
  }

  /// <summary>Tells whether a new part of an identifier begins here.</summary>
  private static bool IsCamelCaseAt(ReadOnlySpan<char> text, int index)
  {
    if (!char.IsUpper(text[index]) || !char.IsLower(text[index - 1]))
    {
      return false;
    }

    // One small letter before capitals is not an identifier but an accidental Caps Lock, or ".NET" in Russian.
    return (index > 1 && char.IsLower(text[index - 2])) || (index + 1 < text.Length && char.IsLower(text[index + 1]));
  }
}
