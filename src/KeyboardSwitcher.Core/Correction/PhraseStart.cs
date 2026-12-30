using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>
/// The first word of a phrase has no context, but many sentences begin with a short word such as "Да" or "Я". So the
/// frequency of the word replaces the context there, if nothing else speaks against usual text (AL-6).
/// </summary>
internal static class PhraseStart
{
  // The marks of a sentence. A hyphen is not among them: "yt-dlp" has the keys of "не-вдз".
  private const string SentenceMarks = ".,?!:;";

  /// <summary>
  /// Russian short forms whose keys are the most frequent English words "in", "of", "us" and "uh". People begin messages
  /// with them, and the word list has no useful frequency for them.
  /// </summary>
  private static readonly string[] ShortForms = ["шт", "ща", "гы", "гр"];

  /// <summary>Tells whether a short word needs only its frequency and no context.</summary>
  /// <param name="typed">The word as typed.</param>
  /// <param name="other">The other reading of the keys.</param>
  /// <param name="active">The language of the active layout.</param>
  /// <param name="layouts">The two working layouts.</param>
  /// <param name="situation">What is known about the word.</param>
  public static bool IsFrequencyEnough(
    ReadOnlySpan<char> typed,
    ReadOnlySpan<char> other,
    Language active,
    WorkingLayouts layouts,
    CorrectionSituation situation)
  {
    if (situation is not { IsPhraseStart: true, Moment: WordMoment.EndOfWord, Mode: ApplicationMode.Normal }
      || situation.Phrase.Language is not null)
    {
      return false;
    }

    var letters = 0;
    foreach (var character in other)
    {
      letters += char.IsLetter(character) ? 1 : 0;
    }

    var (before, after, _) = situation.Surroundings;
    if (letters <= 1)
    {
      // One letter with a mark or before Enter is often an item of a list, an answer or a name of a variable.
      return other.Length == 1 && situation.IsBeforeSpace && before == KeyboardLayout.NoCharacter;
    }

    return !IsShortForm(typed) && (after == KeyboardLayout.NoCharacter || IsSentenceMark(after, active, layouts));
  }

  private static bool IsShortForm(ReadOnlySpan<char> word)
  {
    foreach (var form in ShortForms)
    {
      if (word.Equals(form, StringComparison.OrdinalIgnoreCase))
      {
        return true;
      }
    }

    return false;
  }

  /// <summary>Whether the mark after the word ends a part of a sentence in the other layout, like the word itself.</summary>
  private static bool IsSentenceMark(char mark, Language active, WorkingLayouts layouts) =>
    layouts[active].TryGetStroke(mark, out var key)
    && SentenceMarks.Contains(layouts.OtherThan(active).GetCharacter(key));
}
