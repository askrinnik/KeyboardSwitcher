using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.QualityTests;

/// <summary>
/// Types the words that a text writes with one capital, once each with Shift held for two letters, while all other words
/// are typed correctly. Names count too, because people begin them with Shift.
/// </summary>
internal static partial class LongShiftMeasurement
{
  private const int FrequentWords = 40;

  /// <summary>Types each word once in its own and once in the wrong layout.</summary>
  /// <param name="sentences">The text.</param>
  /// <param name="language">The language of the first word.</param>
  /// <param name="simulator">The user and the program.</param>
  public static List<LongShiftOutcome> Run(IEnumerable<string> sentences, Language language, TypingSimulator simulator)
  {
    var outcomes = new List<LongShiftOutcome>();
    foreach (var sentence in sentences)
    {
      var state = default(TypingState);
      foreach (var text in QualityMeasurement.SplitTyped(sentence))
      {
        if (!simulator.TryGetKeys(text, language, out var keys, out var typedLanguage))
        {
          continue;
        }

        language = typedLanguage;
        foreach (Match match in WordWithOneCapital.Matches(text))
        {
          outcomes.Add(Type(text, match, language, simulator, state));
          outcomes.Add(Type(text, match, language, simulator, state with { IsLayoutWrong = true }));
        }

        state = simulator.Type(keys, language, state, []);
      }
    }

    return outcomes;
  }

  /// <summary>Returns a table with one column for each text, and the most frequent words that were not repaired.</summary>
  public static string CreateReport(string title, IReadOnlyList<(string Name, List<LongShiftOutcome> Outcomes)> texts)
  {
    var report = new StringBuilder();
    report.AppendLine(CultureInfo.InvariantCulture, $"Long Shift, {title}");
    AppendRow("", texts.Select(text => text.Name));
    AppendRates("Repaired, 4+ letters", RepairedLongWords);
    AppendRates("Repaired, 3 letters", outcomes => Rate.Of(
      outcomes.Where(word => word is { StartedWrong: false, Letters: 3 }), word => word.IsRepaired));
    AppendRates("Wrong layout too: repaired", outcomes => Rate.Of(
      outcomes.Where(word => word.StartedWrong), word => word.IsRepaired));
    AppendRates("Wrong layout too: layout right", outcomes => Rate.Of(
      outcomes.Where(word => word.StartedWrong), word => word.IsLayoutRight));
    foreach (var (name, outcomes) in texts)
    {
      var frequent = outcomes
        .Where(word => word is { StartedWrong: false, IsRepaired: false, Letters: >= 4 })
        .GroupBy(word => word.Meant)
        .OrderByDescending(group => group.Count())
        .ThenBy(group => group.Key, StringComparer.Ordinal)
        .Take(FrequentWords)
        .Select(group => $"{group.Key} ({group.Count()})");
      report.AppendLine(CultureInfo.InvariantCulture, $"{name}, not repaired, 4+ letters: {string.Join("  ", frequent)}");
    }

    return report.ToString();

    void AppendRates(string name, Func<List<LongShiftOutcome>, Rate> measure) => AppendRow(
      name,
      texts.Select(text => measure(text.Outcomes)).Select(rate =>
        string.Create(CultureInfo.InvariantCulture, $"{rate.Percent:F2}% ({rate.Count}/{rate.Total})")));

    void AppendRow(string name, IEnumerable<string> cells) =>
      report.AppendLine(CultureInfo.InvariantCulture, $"{name,-32}{string.Concat(cells.Select(cell => $"{cell,24}"))}");
  }

  /// <summary>The words that were typed in their own layout. Three letters have a stricter condition of their own.</summary>
  public static Rate RepairedLongWords(IEnumerable<LongShiftOutcome> outcomes) => Rate.Of(
    outcomes.Where(word => word is { StartedWrong: false, Letters: >= 4 }), word => word.IsRepaired);

  // "It's" is left out: with an apostrophe it never has the shape that FR-21 corrects.
  [GeneratedRegex(@"(?<!\p{L}'?)\p{Lu}\p{Ll}{2,}(?!'?\p{L})", RegexOptions.CultureInvariant)]
  private static partial Regex WordWithOneCapital { get; }

  private static LongShiftOutcome Type(
    string text, Match match, Language language, TypingSimulator simulator, TypingState state)
  {
    var slip = match.Value[..2].ToUpperInvariant() + match.Value[2..];
    var typed = text[..match.Index] + slip + text[(match.Index + slip.Length)..];
    Assert.True(simulator.TryGetKeys(typed, language, out var keys, out var typedLanguage) && typedLanguage == language);

    var words = new List<WordOutcome>();
    simulator.Type(keys, language, state, words);
    var word = words.First(word => word.Text.Contains(slip, StringComparison.Ordinal));

    return new LongShiftOutcome(
      word.Text.Replace(slip, match.Value, StringComparison.Ordinal), word.Screen, match.Length, state.IsLayoutWrong);
  }
}
