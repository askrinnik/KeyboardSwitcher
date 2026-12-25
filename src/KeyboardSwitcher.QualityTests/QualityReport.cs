using System.Globalization;
using System.Text;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.QualityTests;

/// <summary>Writes the numbers as text. The words in it are from the public files of <c>data/</c>.</summary>
internal static class QualityReport
{
  private const int FrequentWords = 12;

  /// <summary>Returns a table with one line for each metric, and the most frequent words that failed.</summary>
  public static string Create(string title, SampleMeasurement russian, SampleMeasurement english)
  {
    var report = new StringBuilder();
    report.AppendLine(CultureInfo.InvariantCulture, $"Quality of the corrections, {title} sample");
    report.AppendLine(CultureInfo.InvariantCulture, $"{"",-38}{"Russian",24}{"English",24}{"Both",10}");
    foreach (var metric in QualityMetric.All)
    {
      AppendMetric(metric.Name, metric.Measure(russian.Normal), metric.Measure(english.Normal));
    }

    foreach (var metric in QualityMetric.Targets)
    {
      AppendMetric($"Careful: {metric.Name}", metric.Measure(russian.Careful), metric.Measure(english.Careful));
    }

    foreach (var (language, normal) in new[] { ("Russian", russian.Normal), ("English", english.Normal) })
    {
      report.AppendLine(CultureInfo.InvariantCulture, $"{language}: {normal.SkippedWords} words skipped, no layout types them");
      AppendWords(report, "changed falsely", normal.Correct.Where(word => word.IsCorrected));
      AppendWords(report, "not fixed, 4+ letters", normal.SingleWrong.Where(word => word is { IsRight: false, Letters: >= 4 }));
      AppendWords(report, "not fixed, 1-3 letters, context", normal.SingleWrong.Where(word => word is { IsRight: false, Letters: < 4, HasContext: true }));
    }

    return report.ToString();

    void AppendMetric(string name, Rate first, Rate second) => report.AppendLine(
      CultureInfo.InvariantCulture,
      $"{name,-38}{Format(first),24}{Format(second),24}{(first + second).Percent,9:F3}%");
  }

  /// <summary>Returns a table of the technical text with one line for each kind, and the most frequent errors.</summary>
  public static string CreateTechnical(string part, IReadOnlyDictionary<string, SampleMeasurement> kinds)
  {
    (string Name, QualityMetric Metric, ApplicationMode Mode)[] columns =
    [
      ("False", QualityMetric.FalseCorrections, ApplicationMode.Normal),
      ("False, careful", QualityMetric.FalseCorrections, ApplicationMode.Careful),
      ("Fixed", QualityMetric.AllWords, ApplicationMode.Normal),
      ("Fixed, careful", QualityMetric.AllWords, ApplicationMode.Careful),
    ];

    var report = new StringBuilder();
    report.AppendLine(CultureInfo.InvariantCulture, $"Technical text, {part} part");
    AppendRow("", columns.Select(column => column.Name));
    foreach (var (kind, sample) in kinds)
    {
      AppendRow(kind, columns.Select(column => Format(column.Metric.Measure(sample[column.Mode]))));
    }

    AppendRow("all", columns.Select(column => Format(
      kinds.Values.Aggregate(default(Rate), (sum, sample) => sum + column.Metric.Measure(sample[column.Mode])))));

    foreach (var mode in new[] { ApplicationMode.Normal, ApplicationMode.Careful })
    {
      var samples = kinds.Values.Select(sample => sample[mode]).ToList();
      report.AppendLine(CultureInfo.InvariantCulture, $"{mode}: {samples.Sum(sample => sample.SkippedWords)} words skipped, no layout types them");
      AppendWords(report, "changed falsely", samples.SelectMany(sample => sample.Correct).Where(word => word.IsCorrected));
      AppendWords(report, "not fixed", samples.SelectMany(sample => sample.SingleWrong).Where(word => !word.IsRight));
    }

    return report.ToString();

    void AppendRow(string name, IEnumerable<string> cells) =>
      report.AppendLine(CultureInfo.InvariantCulture, $"{name,-12}{string.Concat(cells.Select(cell => $"{cell,20}"))}");
  }

  private static void AppendWords(StringBuilder report, string name, IEnumerable<WordOutcome> words)
  {
    var frequent = words
      .GroupBy(word => word.Text.ToLowerInvariant())
      .OrderByDescending(group => group.Count())
      .ThenBy(group => group.Key, StringComparer.Ordinal)
      .Take(FrequentWords)
      .Select(group => $"{group.Key} ({group.Count()})");
    report.AppendLine(CultureInfo.InvariantCulture, $"  {name}: {string.Join("  ", frequent)}");
  }

  private static string Format(Rate rate) =>
    string.Create(CultureInfo.InvariantCulture, $"{rate.Percent:F3}% ({rate.Count}/{rate.Total})");
}
