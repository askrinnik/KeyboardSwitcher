namespace KeyboardSwitcher.Core.Detection;

/// <summary>
/// The numbers that tune the detection. Scores are natural logarithms of the uses per billion words, see
/// <see cref="WordInfo.LogFrequency"/>. A margin is the difference between the scores of the two readings.
/// </summary>
public sealed record DetectionOptions
{
  /// <summary>The start values from <c>doc/dictionary-analysis.md</c>.</summary>
  public static DetectionOptions Default { get; } = new();

  /// <summary>A correction at the end of a word needs a margin above this value (AL-4).</summary>
  public double EndOfWordThreshold { get; init; } = 4;

  /// <summary>
  /// A correction to a word that the dictionary does not have needs a margin above this value. Both readings are then
  /// often unknown, and the trigrams alone take too many names and slang words for errors.
  /// </summary>
  public double UnknownWordThreshold { get; init; } = 8;

  /// <summary>A correction inside a word needs a margin above this value (AL-5).</summary>
  public double InsideWordThreshold { get; init; } = 8;

  /// <summary>A correction in the careful mode needs a margin above this value (AL-5).</summary>
  public double CarefulThreshold { get; init; } = 8;

  /// <summary>A correction inside a word needs at least so many letters (FR-10).</summary>
  public int MinInsideWordLetters { get; init; } = 4;

  /// <summary>
  /// A correction of keys that can be the rest of a longer word needs a known word with at least so many letters (AL-4).
  /// The rest of a correct word is rarely a word of the other language, and with this length almost never.
  /// </summary>
  public int MinPartLetters { get; init; } = 5;

  /// <summary>
  /// A word of one or two letters needs no context at the start of a phrase if its score is at least this value (AL-6).
  /// It is about 730 uses per million, such as "во" or "us". See <c>doc/quality.md</c> for the measurement.
  /// </summary>
  public double PhraseStartMinimum { get; init; } = 13.5;

  /// <summary>Added to the reading in the language of the previous words (AL-3).</summary>
  public double ContextBonus { get; init; } = 3;

  /// <summary>The lowest score of a known word. The sources have no count for many rare forms.</summary>
  public double KnownWordMinimum { get; init; } = 3;

  /// <summary>
  /// The lowest score of a technical term. The word files have no term that shares its keys with a word of the other
  /// language from one use per million, which is 6.9. So this value protects a term also after words of the other
  /// language.
  /// </summary>
  public double TechnicalTermMinimum { get; init; } = 7;

  /// <summary>
  /// Unknown typed words up to this length are often abbreviations that no source has, such as "btn". 12% of all
  /// combinations of three Latin letters are the keys of a Russian word, but only 1.7% of those of four.
  /// </summary>
  public int MaxAbbreviationLetters { get; init; } = 3;

  /// <summary>
  /// Such a short unknown word is only replaced by words with at least this score. Rarer ones, such as "иет" for "btn",
  /// are more probably a hit by chance. The value is one use per million, and every technical term reaches it.
  /// </summary>
  public double AbbreviationRivalMinimum { get; init; } = 6.9;

  /// <summary>
  /// The highest score of an unknown word. It is below <see cref="KnownWordMinimum"/>, because a word that no source has
  /// is rarer than every known one.
  /// </summary>
  public double UnknownWordMaximum { get; init; } = 2;

  /// <summary>
  /// The logarithm of the probability of a letter in a usual word. An unknown word loses only what it is below this on
  /// average, so that the length alone does not make a word unlikely.
  /// </summary>
  public double TypicalLetterLogProbability { get; init; } = -2.4;

  /// <summary>Taken from a reading for each mark in its usual place, for example a comma after a word.</summary>
  public double UsualMarkPenalty { get; init; } = 1;

  /// <summary>
  /// Taken from a reading for each mark on the wrong side, for example a comma before a word. Without it the Russian word
  /// "беру" would lose against ",the".
  /// </summary>
  public double UnusualMarkPenalty { get; init; } = 10;

  /// <summary>
  /// Taken from a reading for each mark between letters, except a hyphen and an apostrophe (FR-16). The mark divides the
  /// reading into two words with two scores. The logarithm of a billion, 20.7, makes their sum the score of the pair.
  /// </summary>
  public double MiddleMarkPenalty { get; init; } = 20;

  /// <summary>Checks that the values fit together.</summary>
  /// <exception cref="ArgumentException">A value is not finite, has a wrong sign or contradicts another one.</exception>
  internal void Validate()
  {
    // The comparisons are written so that NaN fails them.
    Check(EndOfWordThreshold is >= 0 and < double.PositiveInfinity, nameof(EndOfWordThreshold));
    Check(UnknownWordThreshold >= EndOfWordThreshold && double.IsFinite(UnknownWordThreshold), nameof(UnknownWordThreshold));
    Check(InsideWordThreshold >= EndOfWordThreshold && double.IsFinite(InsideWordThreshold), nameof(InsideWordThreshold));
    Check(CarefulThreshold >= EndOfWordThreshold && double.IsFinite(CarefulThreshold), nameof(CarefulThreshold));

    // Shorter words have their own rule (AL-6), which needs the whole word.
    Check(MinInsideWordLetters > LanguageDetector.MaxShortWordLetters, nameof(MinInsideWordLetters));
    Check(MinPartLetters > LanguageDetector.MaxShortWordLetters, nameof(MinPartLetters));
    Check(
      PhraseStartMinimum >= KnownWordMinimum && double.IsFinite(PhraseStartMinimum),
      nameof(PhraseStartMinimum));
    Check(ContextBonus is >= 0 and < double.PositiveInfinity, nameof(ContextBonus));
    Check(double.IsFinite(UnknownWordMaximum), nameof(UnknownWordMaximum));
    Check(KnownWordMinimum >= UnknownWordMaximum && double.IsFinite(KnownWordMinimum), nameof(KnownWordMinimum));
    Check(TechnicalTermMinimum >= KnownWordMinimum && double.IsFinite(TechnicalTermMinimum), nameof(TechnicalTermMinimum));
    Check(MaxAbbreviationLetters >= 0, nameof(MaxAbbreviationLetters));
    Check(
      AbbreviationRivalMinimum <= TechnicalTermMinimum && double.IsFinite(AbbreviationRivalMinimum),
      nameof(AbbreviationRivalMinimum));
    Check(TypicalLetterLogProbability is <= 0 and > double.NegativeInfinity, nameof(TypicalLetterLogProbability));
    Check(UsualMarkPenalty is >= 0 and < double.PositiveInfinity, nameof(UsualMarkPenalty));
    Check(UnusualMarkPenalty >= UsualMarkPenalty && double.IsFinite(UnusualMarkPenalty), nameof(UnusualMarkPenalty));
    Check(MiddleMarkPenalty >= UsualMarkPenalty && double.IsFinite(MiddleMarkPenalty), nameof(MiddleMarkPenalty));
  }

  private static void Check(bool isValid, string name)
  {
    if (!isValid)
    {
      throw new ArgumentException($"The detection option {name} is out of range or contradicts another option.");
    }
  }
}
