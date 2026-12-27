using System.Globalization;
using System.Text;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.QualityTests;

/// <summary>
/// Types the rest of every word in its own layout, as a user does who deleted the end of a word that the program does
/// not know and types it again. A correction is always wrong then.
/// </summary>
internal static class RestOfWordMeasurement
{
  private const int FrequentWords = 12;

  /// <summary>Types all proper ends of the words of a text, each one as the first input after the deletion.</summary>
  /// <param name="sentences">The text.</param>
  /// <param name="language">The language of the first word.</param>
  /// <param name="simulator">The user and the program.</param>
  public static List<WordOutcome> Run(IEnumerable<string> sentences, Language language, TypingSimulator simulator)
  {
    var outcomes = new List<WordOutcome>();
    var state = new TypingState(IsLayoutWrong: false, Phrase: default, MayBePart: true);
    foreach (var text in sentences.SelectMany(QualityMeasurement.SplitTyped))
    {
      if (!simulator.TryGetKeys(text, language, out var keys, out var typedLanguage))
      {
        continue;
      }

      language = typedLanguage;
      for (var start = 1; start < text.Length; start++)
      {
        if (IsInsideWord(text, start))
        {
          var words = new List<WordOutcome>();
          simulator.Type(keys[start..], language, state, words);
          outcomes.Add(words[0]);
        }
      }
    }

    return outcomes;
  }

  /// <summary>The share of the wrong changes among the ends with a number of letters.</summary>
  public static Rate Changed(IEnumerable<WordOutcome> outcomes, int minLetters, int maxLetters = int.MaxValue) => Rate.Of(
    outcomes.Where(word => word.Letters >= minLetters && word.Letters <= maxLetters), word => word.IsCorrected);

  /// <summary>Returns a table with one line for each length, and the most frequent ends that were changed.</summary>
  public static string CreateReport(string title, IReadOnlyList<(string Name, List<WordOutcome> Outcomes)> columns)
  {
    var report = new StringBuilder();
    report.AppendLine(CultureInfo.InvariantCulture, $"Rest of a word, changed wrongly, {title}");
    AppendRow("Letters", columns.Select(column => column.Name));
    for (var letters = 1; letters <= 6; letters++)
    {
      AppendRates(letters.ToString(CultureInfo.InvariantCulture), letters, letters);
    }

    AppendRates("7+", 7, int.MaxValue);
    AppendRates("5+", 5, int.MaxValue);
    foreach (var (name, outcomes) in columns)
    {
      var frequent = outcomes
        .Where(word => word is { IsCorrected: true, Letters: >= 5 })
        .GroupBy(word => $"{word.Text}/{word.Screen}")
        .OrderByDescending(group => group.Count())
        .ThenBy(group => group.Key, StringComparer.Ordinal)
        .Take(FrequentWords)
        .Select(group => $"{group.Key} ({group.Count()})");
      report.AppendLine(CultureInfo.InvariantCulture, $"{name}, 5+ letters: {string.Join("  ", frequent)}");
    }

    return report.ToString();

    void AppendRates(string name, int minLetters, int maxLetters) => AppendRow(
      name,
      columns.Select(column => Changed(column.Outcomes, minLetters, maxLetters)).Select(rate =>
        string.Create(CultureInfo.InvariantCulture, $"{rate.Percent:F3}% ({rate.Count}/{rate.Total})")));

    void AppendRow(string name, IEnumerable<string> cells) =>
      report.AppendLine(CultureInfo.InvariantCulture, $"{name,-10}{string.Concat(cells.Select(cell => $"{cell,26}"))}");
  }

  // The apostrophe in "don't" does not end the word.
  private static bool IsInsideWord(string text, int start) =>
    char.IsLetter(text[start])
    && (char.IsLetter(text[start - 1]) || (text[start - 1] == '\'' && start > 1 && char.IsLetter(text[start - 2])));
}
