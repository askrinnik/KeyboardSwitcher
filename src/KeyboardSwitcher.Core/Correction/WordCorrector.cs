using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>
/// Decides what happens to a word: the rules, the detection of the language and the letter case in one step. It has no
/// state besides the loaded data and allocates nothing, so the keyboard hook can call it.
/// </summary>
/// <remarks>
/// The first answer wins:
/// <code>
/// 1. mode and layout   no automatic correction in this mode, or a foreign layout is on
/// 2. rules             keep the text, or replace it by the variant
/// 3. detection         the other reading is better by the threshold; protected text also needs a proof
/// 4. letter case       of the reading that step 3 chose, only at the end of a word in the normal mode
/// </code>
/// Keys that can be the rest of a longer word are changed only by step 3, and only to a long known word. Such a word is
/// then a whole one, so step 4 follows. Without a change they tell nothing about the language of the phrase.
/// </remarks>
/// <param name="detector">The detector with the data of both languages.</param>
public sealed class WordCorrector(LanguageDetector detector)
{
  // One use per million words. Units and degrees such as "МГц" and "BSc" are in the word lists too, but below it.
  private const double UsualWord = 7;

  private readonly LanguageDetector _detector = detector ?? throw new ArgumentNullException(nameof(detector));

  /// <summary>Decides about one word.</summary>
  /// <param name="keys">The keys after the last boundary, without the boundary that ended the word (FR-13).</param>
  /// <param name="layouts">The two working layouts.</param>
  /// <param name="rules">The rules, made for the same layouts.</param>
  /// <param name="situation">Everything else that matters.</param>
  /// <param name="destination">
  /// Gets the new text if the word is corrected. It has one character for each key. Otherwise the span stays untouched.
  /// </param>
  /// <exception cref="ArgumentException">The destination is shorter than the word.</exception>
  public CorrectionDecision Decide(
    ReadOnlySpan<KeyStroke> keys,
    WorkingLayouts layouts,
    WordRuleSet rules,
    CorrectionSituation situation,
    Span<char> destination)
  {
    ArgumentNullException.ThrowIfNull(layouts);
    ArgumentNullException.ThrowIfNull(rules);
    if (destination.Length < keys.Length)
    {
      throw new ArgumentException("The destination is shorter than the word.", nameof(destination));
    }

    var isEndOfWord = situation.Moment == WordMoment.EndOfWord;
    if (!(situation.Mode == ApplicationMode.Normal || (situation.Mode == ApplicationMode.Careful && isEndOfWord)))
    {
      return CorrectionDecision.Skip(SkipReason.Mode, situation.Phrase);
    }

    if (situation.ActiveLayout is not { } active)
    {
      return CorrectionDecision.Skip(SkipReason.ForeignLayout, situation.Phrase);
    }

    // Such a long input is not a word. The limit keeps the readings on the stack.
    if (keys.Length > LanguageDetector.MaxKeys)
    {
      return CorrectionDecision.Skip(SkipReason.LowConfidence, situation.Phrase);
    }

    Span<char> buffer = stackalloc char[2 * LanguageDetector.MaxKeys];
    var typed = buffer[..keys.Length];
    var other = buffer.Slice(LanguageDetector.MaxKeys, keys.Length);
    layouts[active].Read(keys, typed);
    layouts.OtherThan(active).Read(keys, other);

    var isAfterCapitals = situation.Phrase.IsInCapitals && situation.Phrase.Language == active;
    var rule = rules.Decide(typed, other, new WordRuleSituation(situation.Moment, situation.IsCapsLockOn, isAfterCapitals));
    if (rule.Outcome == WordRuleOutcome.KeepText || (situation.MayBePart && rule.Outcome != WordRuleOutcome.NoRule))
    {
      // The rule confirms the text, so its layout is right. An unfinished word confirms nothing, and neither does a part.
      return CorrectionDecision.Skip(
        SkipReason.Rule,
        isEndOfWord && !situation.MayBePart ? situation.Phrase.After(active, typed) : situation.Phrase);
    }

    if (rule is { Outcome: WordRuleOutcome.Replace, Language: { } variantLanguage })
    {
      rule.WriteReplacement(typed, other, destination);
      return CorrectionDecision.Correct(
        CorrectionReason.Rule,
        variantLanguage,
        situation.Phrase.After(variantLanguage, destination[..keys.Length]));
    }

    return DecideByAlgorithm(keys, layouts, typed, other, active, situation, destination);
  }

  /// <summary>
  /// Reads the keys for a manual correction while a foreign layout is on (FR-5). The more probable of the two working
  /// layouts wins. If both are equally probable, which happens to keys without letters, it is the one of the phrase, then
  /// the English one: foreign layouts are mostly Latin and their marks are nearer to it.
  /// </summary>
  /// <param name="keys">The keys of the word.</param>
  /// <param name="layouts">The two working layouts.</param>
  /// <param name="phraseLanguage">The language of the previous words, or null if it is unknown.</param>
  /// <param name="destination">Gets the text, one character for each key. It has no meaning if the result is false.</param>
  /// <param name="language">The language of the layout to switch to.</param>
  /// <returns>False if there are no keys, or if both layouts have a key without a character.</returns>
  /// <exception cref="ArgumentException">The destination is shorter than the word.</exception>
  public bool TryReadForeignInput(
    ReadOnlySpan<KeyStroke> keys,
    WorkingLayouts layouts,
    Language? phraseLanguage,
    Span<char> destination,
    out Language language)
  {
    ArgumentNullException.ThrowIfNull(layouts);

    language = _detector.Decide(keys, layouts, new WordSituation(ActiveLayout: null, phraseLanguage)).Language
      ?? phraseLanguage
      ?? Language.English;
    if (layouts[language].Read(keys, destination))
    {
      return keys.Length > 0;
    }

    language = OtherThan(language);
    return layouts[language].Read(keys, destination);
  }

  private CorrectionDecision DecideByAlgorithm(
    ReadOnlySpan<KeyStroke> keys,
    WorkingLayouts layouts,
    ReadOnlySpan<char> typed,
    ReadOnlySpan<char> other,
    Language active,
    CorrectionSituation situation,
    Span<char> destination)
  {
    var phrase = situation.Phrase;
    var isEndOfWord = situation.Moment == WordMoment.EndOfWord;
    var strictness = situation.Mode == ApplicationMode.Careful ? DetectionStrictness.Careful : DetectionStrictness.Normal;
    var detection = _detector.Decide(
      keys,
      layouts,
      new WordSituation(
        active,
        phrase.Language,
        situation.Moment,
        strictness,
        situation.MayBePart,
        IsFrequencyEnough: PhraseStart.IsFrequencyEnough(typed, other, active, layouts, situation)));

    var isWholeWord = isEndOfWord && !situation.MayBePart;
    var isOtherBetter = detection.Language is { } better && better != active;
    if (isOtherBetter)
    {
      var isProtected = ProtectedText.IsProtected(typed, other, keys, active, situation.Surroundings, phrase);
      var isAfterQuotationMark = ProtectedText.IsAfterQuotationMark(other, active, layouts, situation.Surroundings, phrase);
      if (!detection.IsCorrectionJustified)
      {
        // Text that is probably technical tells nothing about the language of the phrase.
        return CorrectionDecision.Skip(
          SkipReason.LowConfidence,
          isWholeWord && !isProtected ? phrase.After(OtherThan(active), typed) : phrase);
      }

      if (isProtected && !(isEndOfWord && IsVeryHighConfidence(detection, other, isAfterQuotationMark)))
      {
        return CorrectionDecision.Skip(SkipReason.ProtectedText, phrase);
      }
    }

    var language = isOtherBetter ? OtherThan(active) : active;
    var text = isOtherBetter ? other : typed;

    // A rest of a longer word does not become a long known word by accident, so the correction proves a whole word.
    var isCaseDecidable = isWholeWord || (isEndOfWord && (isOtherBetter || situation.IsLayoutCorrected));
    var letterCase = isCaseDecidable && MayCorrectLetterCase(situation, active, isOtherBetter)
      ? CorrectLetterCase(text, keys, language, mustBeKnown: situation.MayBePart, destination)
      : LetterCaseCorrection.None;
    if (letterCase == LetterCaseCorrection.None)
    {
      if (!isOtherBetter)
      {
        // Without a language both readings are equally good or have no letters.
        var isLanguageKnown = isWholeWord && detection.Language is not null;
        return CorrectionDecision.Skip(SkipReason.NotNeeded, isLanguageKnown ? phrase.After(active, typed) : phrase);
      }

      text.CopyTo(destination);
    }

    return CorrectionDecision.Correct(
      isOtherBetter ? CorrectionReason.Algorithm : CorrectionReason.LetterCase,
      language,
      isEndOfWord ? phrase.After(language, destination[..keys.Length]) : phrase,
      mustTurnCapsLockOff: situation.IsCapsLockOn && letterCase == LetterCaseCorrection.CapsLock);
  }

  // Identifiers have their own letter case. A proof for the other layout means that the word is usual text.
  private static bool MayCorrectLetterCase(CorrectionSituation situation, Language active, bool isLayoutCorrected) =>
    situation is { IsLetterCaseCorrectionOn: true, Mode: ApplicationMode.Normal }
    && (isLayoutCorrected
      || situation.Surroundings.Before == '-'
      || !ProtectedText.IsJoined(active, situation.Surroundings));

  private bool IsVeryHighConfidence(LanguageDecision detection, ReadOnlySpan<char> reading, bool isAfterQuotationMark) =>
    detection.Language is { } language
    && detection.Margin > _detector.Options.CarefulThreshold
    && ProtectedText.IsProof(reading, _detector.ModelOf(language).Words, isAfterQuotationMark);

  /// <summary>
  /// Corrects the letter case of the chosen reading, unless the word list speaks against it. An unknown word stays as
  /// typed, also after a correction of the layout.
  /// </summary>
  private LetterCaseCorrection CorrectLetterCase(
    ReadOnlySpan<char> text,
    ReadOnlySpan<KeyStroke> keys,
    Language language,
    bool mustBeKnown,
    Span<char> destination)
  {
    Span<char> corrected = stackalloc char[text.Length];
    var correction = LetterCaseCorrector.Correct(text, keys, corrected);
    if (correction == LetterCaseCorrection.None)
    {
      return correction;
    }

    // The corrected shapes have only marks around one word.
    var start = 0;
    while (!char.IsLetter(text[start]))
    {
      start++;
    }

    var word = text.Slice(start, LanguageDetector.GetWordLength(text[start..]));
    var isKnown = _detector.ModelOf(language).Words.TryGetWord(word, out var info);

    // English terms have spellings such as "OAuth", "IPsec" and "iOS". Russian ones are written like all other words.
    var isOwnSpelling = language == Language.English && info.IsTechnicalTerm;
    var isProven = correction switch
    {
      // Names of types such as "IEnumerable" have the shape of a long Shift too (FR-21).
      LetterCaseCorrection.LongShift => isKnown,
      LetterCaseCorrection.PossibleLongShift => info.LogFrequency >= UsualWord,
      _ => isKnown || !mustBeKnown,
    };
    if (isOwnSpelling || !isProven)
    {
      return LetterCaseCorrection.None;
    }

    corrected.CopyTo(destination);
    return correction;
  }

  private static Language OtherThan(Language language) =>
    language == Language.Russian ? Language.English : Language.Russian;
}
