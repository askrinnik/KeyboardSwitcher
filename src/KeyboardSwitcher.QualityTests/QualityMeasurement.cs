using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.QualityTests;

/// <summary>Types the sentences of a sample in three ways and collects what happened to every word.</summary>
internal sealed class QualityMeasurement
{
  // Marks that word processors insert, and the marks that people type.
  private static readonly Dictionary<char, string> TypedMarks = new()
  {
    ['\u201C'] = "\"",
    ['\u201D'] = "\"",
    ['\u201E'] = "\"",
    ['\u00AB'] = "\"",
    ['\u00BB'] = "\"",
    ['\u2018'] = "'",
    ['\u2019'] = "'",
    ['\u2013'] = "-",
    ['\u2014'] = "-",
    ['\u2026'] = "...",
  };

  private readonly List<WordOutcome> _correct = [];
  private readonly List<WordOutcome> _singleWrong = [];
  private readonly List<WordOutcome> _wrongStart = [];
  private readonly List<SentenceOutcome> _wrongStartSentences = [];

  /// <summary>Every word in its own layout, as a user types who makes no error.</summary>
  public IReadOnlyList<WordOutcome> Correct => _correct;

  /// <summary>
  /// Every word once in the wrong layout, while all words before it were typed correctly. The context is what the
  /// program made of those words.
  /// </summary>
  public IReadOnlyList<WordOutcome> SingleWrong => _singleWrong;

  /// <summary>
  /// The words of sentences that start in the wrong layout, up to and with the first correction. After it the layout is
  /// right, and the user goes on without errors.
  /// </summary>
  public IReadOnlyList<WordOutcome> WrongStart => _wrongStart;

  /// <summary>The same sentences as a whole.</summary>
  public IReadOnlyList<SentenceOutcome> WrongStartSentences => _wrongStartSentences;

  /// <summary>The pieces of text with a letter that no working layout can type. They are not measured.</summary>
  public int SkippedWords { get; private set; }

  /// <summary>Types the sentences.</summary>
  /// <param name="sentences">The sentences of one language.</param>
  /// <param name="language">
  /// The language of the first word. Words of the other language are typed in their own layout, and text without letters
  /// in the one that is on.
  /// </param>
  /// <param name="simulator">The user and the program.</param>
  public static QualityMeasurement Run(IEnumerable<string> sentences, Language language, TypingSimulator simulator)
  {
    var result = new QualityMeasurement();
    foreach (var sentence in sentences)
    {
      result.Add(sentence, language, simulator);
    }

    return result;
  }

  /// <summary>Divides a sentence at the white space, with the marks as people type them.</summary>
  public static string[] SplitTyped(string sentence) => string
    .Concat(sentence.Select(character => TypedMarks.GetValueOrDefault(character) ?? character.ToString()))
    .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

  private void Add(string sentence, Language language, TypingSimulator simulator)
  {
    var correct = default(TypingState);
    var wrongStart = new TypingState(IsLayoutWrong: true, Phrase: default);
    var wrongStartWords = new List<WordOutcome>();
    foreach (var text in SplitTyped(sentence))
    {
      if (!simulator.TryGetKeys(text, language, out var keys, out var typedLanguage))
      {
        SkippedWords += text.Any(char.IsLetter) ? 1 : 0;
        continue;
      }

      language = typedLanguage;
      var words = new List<WordOutcome>();
      simulator.Type(keys, language, correct with { IsLayoutWrong = true }, words);

      // In "что-то" the correction of the first word makes the second one a correct word.
      _singleWrong.AddRange(words.Where(word => word.StartedWrong));

      correct = simulator.Type(keys, language, correct, _correct);
      wrongStart = simulator.Type(keys, language, wrongStart, wrongStartWords);
    }

    wrongStartWords.RemoveAll(word => !word.StartedWrong);
    if (wrongStartWords.Count > 0)
    {
      var firstRight = wrongStartWords.FindIndex(word => word.IsRight);
      _wrongStart.AddRange(wrongStartWords);
      _wrongStartSentences.Add(new SentenceOutcome(
        firstRight < 0 ? null : firstRight + 1,
        wrongStartWords.Count(word => !word.IsRight)));
    }
  }
}
