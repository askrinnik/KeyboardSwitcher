using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.QualityTests;

/// <summary>The part of <see cref="WordCorrector"/> that the simulation needs. Tests replace it with fixed answers.</summary>
internal delegate Verdict Decide(ReadOnlySpan<KeyStroke> word, CorrectionSituation situation, Span<char> destination);

/// <summary>
/// Types text key by key, as the program will see it: a check after each key inside a word, the full decision at a
/// boundary of the layout that is on, and a change of the layout with every correction.
/// </summary>
internal sealed class TypingSimulator(WorkingLayouts layouts, Decide decide, ApplicationMode mode)
{
  /// <summary>Finds the layout that types a piece of text without white space, first the preferred one.</summary>
  /// <returns>False if no layout has all characters, for example "naïve" or a word with letters of both languages.</returns>
  public bool TryGetKeys(string text, Language preferred, out KeyStroke[] keys, out Language language)
  {
    keys = new KeyStroke[text.Length];
    language = preferred;
    if (layouts[preferred].TryGetStrokes(text, keys))
    {
      return true;
    }

    language = OtherThan(preferred);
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
    var surroundings = default(WordSurroundings);
    for (var position = 0; position < keys.Length; position++)
    {
      if (layouts.IsWordBoundary(keys[position], GetActive(language, state)))
      {
        surroundings = surroundings with { Before = layouts[GetActive(language, state)].GetCharacter(keys[position]) };
        continue;
      }

      // The key at the new position is the boundary. Its character follows the layout of the word (FR-13).
      (state, position, var endMark) = TypeWord(keys, position, language, state, surroundings, outcomes);
      surroundings = new WordSurroundings(Before: endMark, JoinedLayout: GetActive(language, state));
    }

    return state;
  }

  private (TypingState State, int End, char EndMark) TypeWord(
    KeyStroke[] keys,
    int start,
    Language language,
    TypingState state,
    WordSurroundings surroundings,
    List<WordOutcome> outcomes)
  {
    var active = GetActive(language, state);
    var typedLayout = active;
    var screen = "";
    int? firstCorrection = null;
    var isLetterCaseCorrected = false;
    var end = start;

    // A correction inside the word changes the layout, and with it the keys that end the word.
    for (; end < keys.Length && !layouts.IsWordBoundary(keys[end], active); end++)
    {
      screen += layouts[active].GetCharacter(keys[end]);
      Correct(keys.AsSpan(start..(end + 1)), WordMoment.InsideWord);
    }

    var endMark = end == keys.Length ? KeyboardLayout.NoCharacter : layouts[active].GetCharacter(keys[end]);
    var word = keys.AsSpan(start..end);
    surroundings = surroundings with { After = endMark };
    var markLayout = active;
    var phrase = Correct(word, WordMoment.EndOfWord);
    if (end < keys.Length
      && active != markLayout
      && layouts[active].GetCharacter(keys[end]) is not KeyboardLayout.NoCharacter and var mark)
    {
      endMark = mark;
    }

    var isEndMarkRight = end == keys.Length || endMark == layouts[language].GetCharacter(keys[end]);

    var meant = Read(word, language);
    if (meant.Any(char.IsLetter))
    {
      outcomes.Add(new WordOutcome(
        meant,
        screen,
        language,
        HasContext: state.Phrase.Language is not null,
        StartedWrong: state.IsLayoutWrong,
        IsCorrected: firstCorrection is not null,
        IsCorrectedInside: firstCorrection < word.Length,
        isLetterCaseCorrected,
        isEndMarkRight,
        HasMarkKeyAtEdge: IsMarkKey(word[0]) || IsMarkKey(word[^1])));
    }

    // A user who typed correctly sees a false correction and takes it back.
    var isLayoutWrong = state.IsLayoutWrong && active != language;
    return (new TypingState(isLayoutWrong, phrase, HasWordBefore: true), end, endMark);

    PhraseContext Correct(ReadOnlySpan<KeyStroke> typed, WordMoment moment)
    {
      Span<char> text = stackalloc char[typed.Length];
      var situation = new CorrectionSituation(
        active,
        state.Phrase,
        moment,
        surroundings,
        mode,
        MayBePart: state.MayBePart,
        IsLayoutCorrected: firstCorrection is not null && active != typedLayout,
        IsPhraseStart: !state.HasWordBefore,
        IsBeforeSpace: end == keys.Length);
      var verdict = decide(typed, situation, text);
      if (verdict.CorrectedTo is { } corrected)
      {
        screen = new string(text);
        isLetterCaseCorrected |= corrected == active;
        active = corrected;
        firstCorrection ??= moment == WordMoment.InsideWord ? typed.Length : int.MaxValue;
      }

      return verdict.Phrase;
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
