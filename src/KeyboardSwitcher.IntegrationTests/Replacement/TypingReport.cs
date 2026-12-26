using System.Globalization;

namespace KeyboardSwitcher.IntegrationTests.Replacement;

/// <summary>Compares typed texts with the expected ones and shows measured times.</summary>
internal sealed class TypingReport
{
  private readonly List<string> _wrong = [];
  private int _rounds;
  private int _lost;
  private int _added;
  private int _reordered;

  public bool IsRight => _wrong.Count == 0;

  public int WrongRounds => _wrong.Count;

  public void Add(string expected, string actual)
  {
    _rounds++;
    if (expected == actual)
    {
      return;
    }

    var missing = CountMissing(expected, actual);
    var added = CountMissing(actual, expected);
    _lost += missing;
    _added += added;
    _reordered += missing == 0 && added == 0 ? 1 : 0;

    // The text is made by the test, so it may be shown.
    _wrong.Add($"expected \"{expected}\", got \"{actual}\"");
  }

  public override string ToString() => string.Join(
    Environment.NewLine,
    _wrong.Prepend(
      $"{_rounds} rounds, {_wrong.Count} wrong: {_lost} characters lost, {_added} doubled or wrong, "
      + $"{_reordered} rounds only reordered"));

  /// <summary>
  /// Writes to the console of the test process: <c>dotnet test</c> shows it also for passed tests, unlike the output of
  /// the test, so it is in the log of CI.
  /// </summary>
  public static void Print(string name, string text) => Console.WriteLine($"[input measurement] {name}: {text}");

  public static void Print(string name, IEnumerable<double> milliseconds)
  {
    var sorted = milliseconds.Order().ToArray();
    Print(name, string.Create(
      CultureInfo.InvariantCulture,
      $"median {At(0.5):F1} ms, p95 {At(0.95):F1} ms, maximum {sorted[^1]:F1} ms, {sorted.Length} rounds"));

    double At(double share) => sorted[(int)Math.Ceiling(share * sorted.Length) - 1];
  }

  /// <summary>Shows times that are mostly far below a millisecond.</summary>
  /// <returns>The 99th percentile in milliseconds.</returns>
  public static double PrintLatency(string name, IEnumerable<double> milliseconds)
  {
    var sorted = milliseconds.Order().ToArray();
    var percentile = At(0.99);
    Print(name, string.Create(
      CultureInfo.InvariantCulture,
      $"median {At(0.5):F3} ms, p99 {percentile:F3} ms, maximum {sorted[^1]:F3} ms, {sorted.Length} events"));
    return percentile;

    double At(double share) => sorted[(int)Math.Ceiling(share * sorted.Length) - 1];
  }

  private static int CountMissing(string text, string from)
  {
    var counts = from.CountBy(character => character).ToDictionary();
    return text.CountBy(character => character)
      .Sum(entry => Math.Max(0, entry.Value - counts.GetValueOrDefault(entry.Key)));
  }
}
