using System.Diagnostics;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.QualityTests;

/// <summary>Measures each decision that a simulated user causes, and nothing of the simulation.</summary>
internal sealed class LatencyRecorder(Decide decide)
{
  private readonly List<(WordMoment Moment, TimeSpan Time)> _times = [];

  /// <summary>All times in the order of the decisions.</summary>
  public IReadOnlyList<TimeSpan> InOrder => [.. _times.Select(entry => entry.Time)];

  /// <summary>Forgets the times of a warm-up.</summary>
  public void Clear() => _times.Clear();

  public Latency Summarize(WordMoment moment) =>
    Latency.Of(_times.Where(entry => entry.Moment == moment).Select(entry => entry.Time));

  public Verdict Decide(ReadOnlySpan<KeyStroke> word, CorrectionSituation situation, Span<char> destination)
  {
    var start = Stopwatch.GetTimestamp();
    var verdict = decide(word, situation, destination);
    var time = Stopwatch.GetElapsedTime(start);
    _times.Add((situation.Moment, time));

    return verdict;
  }
}
