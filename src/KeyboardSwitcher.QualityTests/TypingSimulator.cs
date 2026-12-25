using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.QualityTests;

/// <summary>The part of <see cref="LanguageDetector"/> that the simulation needs. Tests replace it with fixed answers.</summary>
internal delegate LanguageDecision Decide(ReadOnlySpan<KeyStroke> word, WordSituation situation);

/// <summary>
/// Types text key by key, as the program will see it: a check after each key inside a word, the full decision at a
/// boundary of the layout that is on, and a change of the layout with every correction.
/// </summary>
internal sealed class TypingSimulator(WorkingLayouts layouts, Decide decide, DetectionStrictness strictness)
{
  /// <summary>Finds the layout that types a piece of text without white space, first the one of the sentence.</summary>
  /// <returns>False if no layout has all characters, for example "naïve" or a word with letters of both languages.</returns>
  public bool TryGetKeys(string text, Language sentence, out KeyStroke[] keys, out Language language)
  {
    keys = new KeyStroke[text.Length];
    language = sentence;
    if (layouts[sentence].TryGetStrokes(text, keys))
    {
      return true;
    }

    language = OtherThan(sentence);
    return layouts[language].TryGetStrokes(text, keys);
  }

  /// <summary>Types a text without white space and then a space.</summary>
  /// <param name="keys">The keys that the user presses.</param>
  /// <param name="language">The language that the user means.</param>
  /// <param name="state">The state before the first key.</param>
  /// <param name="outcomes">Gets one entry for each word that has a letter.</param>
  /// <returns>The state after the space.</returns>
  public TypingState Type(KeyStroke[] keys, Language language, TypingState state, List<WordOutcome> outcomes)
  {
    for (var position = 0; position < keys.Length; position++)
    {
      if (!layouts.IsWordBoundary(keys[position], GetActive(language, state)))
      {
        // The key at the new position is the boundary.
        (state, position) = TypeWord(keys, position, language, state, outcomes);
      }
    }

    return state;
  }

  private (TypingState State, int End) TypeWord(
    KeyStroke[] keys, int start, Language language, TypingState state, List<WordOutcome> outcomes)
  {
    var active = GetActive(language, state);
    var screen = "";
    int? firstCorrection = null;
    var end = start;

    // A correction inside the word changes the layout, and with it the keys that end the word.
    for (; end < keys.Length && !layouts.IsWordBoundary(keys[end], active); end++)
    {
      screen += layouts[active].GetCharacter(keys[end]);
      CorrectIfJustified(keys.AsSpan(start..(end + 1)), WordMoment.InsideWord);
    }

    var isEndMarkRight = end == keys.Length
      || layouts[active].GetCharacter(keys[end]) == layouts[language].GetCharacter(keys[end]);
    var word = keys.AsSpan(start..end);
    var decision = CorrectIfJustified(word, WordMoment.EndOfWord);

    var meant = Read(word, language);
    if (meant.Any(char.IsLetter))
    {
      outcomes.Add(new WordOutcome(
        meant,
        language,
        HasContext: state.PhraseLanguage is not null,
        StartedWrong: state.IsLayoutWrong,
        IsCorrected: firstCorrection is not null,
        IsCorrectedInside: firstCorrection < word.Length,
        IsRight: screen == meant,
        isEndMarkRight,
        HasMarkKeyAtEdge: IsMarkKey(word[0]) || IsMarkKey(word[^1])));
    }

    // A user who typed correctly sees a false correction and takes it back.
    var isLayoutWrong = state.IsLayoutWrong && active != language;
    return (new TypingState(isLayoutWrong, decision.Language ?? state.PhraseLanguage), end);

    LanguageDecision CorrectIfJustified(ReadOnlySpan<KeyStroke> typed, WordMoment moment)
    {
      var result = decide(typed, new WordSituation(active, state.PhraseLanguage, moment, strictness));
      if (result.IsCorrectionJustified)
      {
        // Not read from the keys again, because the program changes the text that is on the screen.
        screen = layouts.Convert(screen, active).Text;
        active = OtherThan(active);
        firstCorrection ??= moment == WordMoment.InsideWord ? typed.Length : int.MaxValue;
      }

      return result;
    }
  }

  private string Read(ReadOnlySpan<KeyStroke> keys, Language language)
  {
    var text = new char[keys.Length];
    layouts[language].Read(keys, text);

    return new string(text);
  }

  private bool IsMarkKey(KeyStroke stroke) => layouts.Russian.IsLetter(stroke) && !layouts.English.IsLetter(stroke);

  private static Language GetActive(Language language, TypingState state) =>
    state.IsLayoutWrong ? OtherThan(language) : language;

  private static Language OtherThan(Language language) =>
    language == Language.Russian ? Language.English : Language.Russian;
}
