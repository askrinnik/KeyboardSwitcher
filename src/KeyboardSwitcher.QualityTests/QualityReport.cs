using System.Globalization;
using System.Text;

namespace KeyboardSwitcher.QualityTests;

/// <summary>Writes the numbers as text. The words in it are public sentences of Tatoeba.</summary>
internal static class QualityReport
{
  private const int FrequentWords = 8;

  /// <summary>Returns a table with one line for each metric, and the most frequent words that failed.</summary>
  public static string Create(string title, SampleMeasurement russian, SampleMeasurement english)
  {
    var report = new StringBuilder();
    report.AppendLine(CultureInfo.InvariantCulture, $"Detection quality, {title} sample");
    report.AppendLine(CultureInfo.InvariantCulture, $"{"",-38}{"Russian",24}{"English",24}{"Both",10}");
    foreach (var metric in QualityMetric.All)
    {
      var (first, second) = (metric.Measure(russian), metric.Measure(english));
      report.AppendLine(
        CultureInfo.InvariantCulture,
        $"{metric.Name,-38}{Format(first),24}{Format(second),24}{(first + second).Percent,9:F3}%");
    }

    foreach (var (language, sample) in new[] { ("Russian", russian), ("English", english) })
    {
      var normal = sample.Normal;
      report.AppendLine(CultureInfo.InvariantCulture, $"{language}: {normal.SkippedWords} words skipped, no layout types them");
      AppendWords("changed falsely", normal.Correct.Where(word => word.IsCorrected));
      AppendWords("not fixed, 4+ letters", normal.SingleWrong.Where(word => word is { IsRight: false, Letters: >= 4 }));
      AppendWords("not fixed, 1-3 letters, context", normal.SingleWrong.Where(word => word is { IsRight: false, Letters: < 4, HasContext: true }));
    }

    return report.ToString();

    void AppendWords(string name, IEnumerable<WordOutcome> words)
    {
      var frequent = words
        .GroupBy(word => word.Text.ToLowerInvariant())
        .OrderByDescending(group => group.Count())
        .ThenBy(group => group.Key, StringComparer.Ordinal)
        .Take(FrequentWords)
        .Select(group => $"{group.Key} ({group.Count()})");
      report.AppendLine(CultureInfo.InvariantCulture, $"  {name}: {string.Join("  ", frequent)}");
    }
  }

  private static string Format(Rate rate) =>
    string.Create(CultureInfo.InvariantCulture, $"{rate.Percent:F3}% ({rate.Count}/{rate.Total})");
}
