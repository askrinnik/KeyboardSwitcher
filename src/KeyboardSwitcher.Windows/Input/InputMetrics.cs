using System.Diagnostics.Metrics;

namespace KeyboardSwitcher.Windows.Input;

/// <summary>The metrics of the hook. They have no attributes, so they tell nothing about the keys (TEL-4).</summary>
internal sealed class InputMetrics : IDisposable
{
  private readonly Histogram<double> _duration;
  private readonly Counter<long> _reinstalls;

  internal InputMetrics()
  {
    Meter = new Meter(InputThread.MeterName);
    _duration = Meter.CreateHistogram(
      "keyboardswitcher.hook.duration",
      unit: "ms",
      description: "Time to handle one key event in the keyboard hook",
      advice: new InstrumentAdvice<double>
      {
        // Most events take microseconds. 25 ms is the limit of NFR-1, and Windows removes a hook after 1,000 ms.
        HistogramBucketBoundaries = [0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10, 25, 50, 100, 250, 500, 1000],
      });
    _reinstalls = Meter.CreateCounter<long>(
      "keyboardswitcher.hook.reinstalls", description: "How often a removed keyboard hook was installed again");
  }

  internal Meter Meter { get; }

  public void Dispose() => Meter.Dispose();

  internal void RecordDuration(TimeSpan duration) => _duration.Record(duration.TotalMilliseconds);

  internal void CountReinstall() => _reinstalls.Add(1);
}
