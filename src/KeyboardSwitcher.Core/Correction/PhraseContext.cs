using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>
/// What the finished words of a phrase tell about the next one. The default value is the beginning of a phrase. Every
/// decision returns the context for the next word, so the caller only keeps it until the phrase ends.
/// </summary>
/// <param name="Language">The language of the previous word (AL-3), or null if it is unknown.</param>
/// <param name="IsInCapitals">
/// Whether the previous word is in capitals (FR-57). One letter alone, such as "Я", counts only after other capitals.
/// </param>
public readonly record struct PhraseContext(Language? Language = null, bool IsInCapitals = false)
{
  /// <summary>Returns the context after one more word.</summary>
  /// <param name="language">The language of the word.</param>
  /// <param name="text">The word as it is on the screen after the decision.</param>
  internal PhraseContext After(Language language, ReadOnlySpan<char> text)
  {
    var letters = 0;
    var areAllCapitals = true;
    foreach (var character in text)
    {
      if (char.IsLetter(character))
      {
        letters++;
        areAllCapitals &= char.IsUpper(character);
      }
    }

    return letters == 0 ? this : new PhraseContext(language, areAllCapitals && (letters > 1 || IsInCapitals));
  }
}
