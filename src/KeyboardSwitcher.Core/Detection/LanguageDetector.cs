using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Detection;

/// <summary>
/// Compares the Russian and the English reading of the same keys. It has no state besides the loaded data and allocates
/// nothing, so the keyboard hook can call it.
/// </summary>
/// <remarks>
/// The score of a reading is the sum over its words, usually one, minus the penalties for marks that stand next to the
/// letters:
/// <code>
/// known word    max(LogFrequency, minimum of a known word or a technical term)
/// unknown word  maximum of an unknown word + min(0, sum over letters of (trigram logarithm - typical logarithm))
/// </code>
/// The language of the previous words gets a bonus. The margin is the difference of the scores.
/// </remarks>
public sealed class LanguageDetector
{
  /// <summary>Words up to this length need the dictionary and the context, or a high frequency (AL-6).</summary>
  internal const int MaxShortWordLetters = 2;

  // Longer input is not a word. The limit keeps the readings on the stack.
  internal const int MaxKeys = 64;

  private readonly LanguageModel _russian;
  private readonly LanguageModel _english;
  private readonly DetectionOptions _options;

  /// <summary>Creates a detector.</summary>
  /// <param name="russian">The Russian model.</param>
  /// <param name="english">The English model.</param>
  /// <param name="options">The tuning, or null for the defaults.</param>
  /// <exception cref="ArgumentException">A model has the wrong language, or the options contradict each other.</exception>
  public LanguageDetector(LanguageModel russian, LanguageModel english, DetectionOptions? options = null)
  {
    ArgumentNullException.ThrowIfNull(russian);
    ArgumentNullException.ThrowIfNull(english);
    if (russian.Language != Language.Russian || english.Language != Language.English)
    {
      throw new ArgumentException("The models are not Russian and English in this order.");
    }

    _russian = russian;
    _english = english;
    _options = options ?? DetectionOptions.Default;
    _options.Validate();
  }

  /// <summary>The tuning, for decisions that build on the margin.</summary>
  internal DetectionOptions Options => _options;

  /// <summary>Decides which language is meant by the keys of one word.</summary>
  /// <param name="word">
  /// The keys after the last boundary, without the boundary itself. Marks may be among them, because their keys type
  /// letters in the other layout (FR-16).
  /// </param>
  /// <param name="layouts">The two working layouts.</param>
  /// <param name="situation">The active layout, the context, the moment and the strictness.</param>
  public LanguageDecision Decide(ReadOnlySpan<KeyStroke> word, WorkingLayouts layouts, WordSituation situation)
  {
    ArgumentNullException.ThrowIfNull(layouts);

    // The beginning is enough to compare the languages of an input that is too long to be corrected.
    var keys = word.Length > MaxKeys ? word[..MaxKeys] : word;
    Span<char> buffer = stackalloc char[MaxKeys];
    var text = buffer[..keys.Length];
    var isComplete = keys.Length == word.Length;

    isComplete &= layouts.Russian.Read(keys, text);
    var russian = Rate(_russian, text, situation.Moment);
    isComplete &= layouts.English.Read(keys, text);
    var english = Rate(_english, text, situation.Moment);
    if (russian.Letters == 0 && english.Letters == 0)
    {
      return default;
    }

    var difference = russian.Score - english.Score + situation.PhraseLanguage switch
    {
      Language.Russian => _options.ContextBonus,
      Language.English => -_options.ContextBonus,
      _ => 0,
    };
    if (difference == 0)
    {
      return default;
    }

    var (language, better, worse) = difference > 0
      ? (Language.Russian, russian, english)
      : (Language.English, english, russian);
    var margin = Math.Abs(difference);
    var isJustified = isComplete
      && situation.ActiveLayout is { } active
      && active != language
      && IsJustified(better, worse, margin, language, situation);

    return new LanguageDecision(language, margin, isJustified);
  }

  /// <summary>Returns the data of a language.</summary>
  internal LanguageModel ModelOf(Language language) => language == Language.Russian ? _russian : _english;

  private bool IsJustified(Reading result, Reading typed, double margin, Language language, WordSituation situation)
  {
    // Text of marks only, such as a smiley, is what the user wanted.
    if (typed.Letters == 0)
    {
      return false;
    }

    if (situation.MayBePart && !(result is { IsKnown: true, IsPrefix: false } && result.Letters >= _options.MinPartLetters))
    {
      return false;
    }

    if (situation.Moment == WordMoment.InsideWord)
    {
      return situation.Strictness == DetectionStrictness.Normal
        && result.Letters >= _options.MinInsideWordLetters
        && result.IsKnown
        && !typed.IsKnown
        && margin > _options.InsideWordThreshold;
    }

    var isSupported = situation.PhraseLanguage == language
      || (situation.IsFrequencyEnough && result.RarestWord >= _options.PhraseStartMinimum);
    if (result.Letters <= MaxShortWordLetters && !(result.IsKnown && isSupported))
    {
      return false;
    }

    // Nearly every short row of letters is unknown, so its low score says little against it. Marks can hide the length:
    // the keys of "люся" type "k.cz".
    if (!typed.IsKnown
      && Math.Max(typed.Letters, result.Letters) <= _options.MaxAbbreviationLetters
      && result.RarestWord < _options.AbbreviationRivalMinimum)
    {
      return false;
    }

    var threshold = result.IsKnown ? _options.EndOfWordThreshold : _options.UnknownWordThreshold;
    return margin > (situation.Strictness == DetectionStrictness.Careful
      ? Math.Max(threshold, _options.CarefulThreshold)
      : threshold);
  }

  private Reading Rate(LanguageModel model, ReadOnlySpan<char> text, WordMoment moment)
  {
    var letters = 0;
    var score = 0.0;
    var rarestWord = double.PositiveInfinity;
    var isKnown = true;
    var isPrefix = false;
    var previousLength = 0;
    for (var i = 0; i < text.Length;)
    {
      var start = i;
      int length;
      while ((length = GetWordLength(text[i..])) == 0 && i < text.Length)
      {
        i++;
      }

      var marks = text[start..i];

      // The dot in "e.g." does not divide two words.
      var isAbbreviation = previousLength == 1 && length == 1 && marks is ['.'];
      score -= isAbbreviation
        ? _options.UsualMarkPenalty
        : RateMarks(marks, isAfterWord: letters > 0, isBeforeWord: length > 0, ref isKnown);
      if (length == 0)
      {
        break;
      }

      var word = text.Slice(i, length);
      i += length;
      letters += length;
      previousLength = length;
      var isUnfinished = moment == WordMoment.InsideWord && i == text.Length;
      if (!TryRateWord(model, word, out var wordScore))
      {
        isPrefix = isUnfinished && model.Words.HasPrefix(word);
        isKnown &= isPrefix;
        wordScore = isPrefix ? _options.KnownWordMinimum : RateUnknown(model.Trigrams, word, isUnfinished);
      }

      score += wordScore;
      rarestWord = Math.Min(rarestWord, wordScore);
    }

    return letters > 0
      ? new Reading(score, letters, isKnown, isPrefix, rarestWord)
      : new Reading(score + _options.UnknownWordMaximum, 0, IsKnown: false, IsPrefix: false, _options.UnknownWordMaximum);
  }

  /// <summary>Returns the penalty of the characters around the words.</summary>
  private double RateMarks(ReadOnlySpan<char> marks, bool isAfterWord, bool isBeforeWord, ref bool isKnown)
  {
    var penalty = 0.0;
    foreach (var mark in marks)
    {
      if (mark == KeyboardLayout.NoCharacter)
      {
        penalty += _options.MiddleMarkPenalty;
        isKnown = false;
      }
      else if (char.IsDigit(mark))
      {
        isKnown = false;
      }
      else if (mark != '-')
      {
        var isMiddle = isAfterWord && isBeforeWord;
        penalty += isMiddle ? _options.MiddleMarkPenalty
          : IsUsual(mark, isBeforeWord) ? _options.UsualMarkPenalty
          : _options.UnusualMarkPenalty;

        // Quotes and commas belong to usual text, but "c++" is not the word "c".
        isKnown &= !isMiddle && char.IsPunctuation(mark);
      }
    }

    return penalty;
  }

  private bool TryRateWord(LanguageModel model, ReadOnlySpan<char> word, out double score)
  {
    var isKnown = model.Words.TryGetWord(word, out var info);
    var minimum = info.IsTechnicalTerm ? _options.TechnicalTermMinimum : _options.KnownWordMinimum;
    score = Math.Max(info.LogFrequency, minimum);

    return isKnown;
  }

  private double RateUnknown(TrigramModel trigrams, ReadOnlySpan<char> word, bool isUnfinished)
  {
    var (first, second) = (TrigramModel.Boundary, TrigramModel.Boundary);
    var difference = 0.0;
    foreach (var letter in word)
    {
      difference += trigrams.GetLogProbability(first, second, letter) - _options.TypicalLetterLogProbability;
      (first, second) = (second, letter);
    }

    if (!isUnfinished)
    {
      difference += trigrams.GetLogProbability(first, second, TrigramModel.Boundary) - _options.TypicalLetterLogProbability;
    }

    return _options.UnknownWordMaximum + Math.Min(0, difference);
  }

  /// <summary>Returns the number of characters of the word at the beginning of the text, or zero.</summary>
  internal static int GetWordLength(ReadOnlySpan<char> text)
  {
    var end = 0;
    while (end < text.Length
      && (char.IsLetter(text[end])
        || (end > 0 && end + 1 < text.Length && IsApostrophe(text[end]) && char.IsLetter(text[end + 1]))))
    {
      end++;
    }

    return end;
  }

  private static bool IsUsual(char mark, bool isBeforeWord) => mark switch
  {
    '[' or '{' or '(' or '<' or '«' or '`' => isBeforeWord,
    ',' or '.' or ';' or ':' or ']' or '}' or ')' or '>' or '»' => !isBeforeWord,
    _ => true,
  };

  // At the edge of a word it is a quotation mark. A word that lacks it, such as "goin", is only slightly less likely.
  private static bool IsApostrophe(char character) => character is '\'' or '\u2019';

  /// <summary>How the keys look in one language.</summary>
  /// <param name="Score">The logarithmic score without the context.</param>
  /// <param name="Letters">The number of letters, without marks.</param>
  /// <param name="IsKnown">
  /// The dictionary has the word, or inside a word the dictionary has a word that continues it. It is false if digits
  /// or symbols stand next to the letters.
  /// </param>
  /// <param name="IsPrefix">Whether the last word is only the beginning of a word of the dictionary.</param>
  /// <param name="RarestWord">The lowest score of its words, without the marks.</param>
  private readonly record struct Reading(double Score, int Letters, bool IsKnown, bool IsPrefix, double RarestWord);
}
