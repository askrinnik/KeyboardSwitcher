using System.Globalization;

namespace KeyboardSwitcher.QualityTests;

/// <summary>The distribution of the times of many decisions.</summary>
internal sealed record Latency(int Count, TimeSpan Median, TimeSpan Percentile99, TimeSpan Maximum)
{
  /// <summary>Uses the nearest-rank method: a percentile is a time that was really measured.</summary>
  /// <exception cref="InvalidOperationException">Nothing was measured.</exception>
  public static Latency Of(IEnumerable<TimeSpan> times)
  {
    var sorted = times.Order().ToArray();
    if (sorted.Length == 0)
    {
      throw new InvalidOperationException("No decision was measured.");
    }

    return new Latency(sorted.Length, AtPercent(50), AtPercent(99), sorted[^1]);

    TimeSpan AtPercent(int percent) => sorted[(int)Math.Ceiling(sorted.Length * percent / 100.0) - 1];
  }

  public override string ToString() => string.Create(
    CultureInfo.InvariantCulture,
    $"median {Median.TotalMicroseconds:F1} us, 99% {Percentile99.TotalMicroseconds:F1} us, maximum {Maximum.TotalMicroseconds:F1} us, {Count} decisions");
}
