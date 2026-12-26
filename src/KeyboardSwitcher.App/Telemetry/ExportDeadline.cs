using System.Diagnostics;

namespace KeyboardSwitcher.App.Telemetry;

/// <summary>
/// The time after which a session sends nothing more. All its exporters share it, so the end of the session does not get
/// longer with their number.
/// </summary>
internal sealed class ExportDeadline
{
  private long _timestamp = long.MaxValue;

  public bool HasPassed => Stopwatch.GetTimestamp() >= Volatile.Read(ref _timestamp);

  /// <summary>The time until the deadline in milliseconds, 0 if it has passed.</summary>
  public int RemainingMilliseconds => GetRemainingMilliseconds(Volatile.Read(ref _timestamp));

  public static long After(TimeSpan time) => Stopwatch.GetTimestamp() + (long)(time.TotalSeconds * Stopwatch.Frequency);

  public static int GetRemainingMilliseconds(long timestamp)
  {
    var now = Stopwatch.GetTimestamp();
    return timestamp <= now
      ? 0
      : (int)Math.Min(int.MaxValue, Stopwatch.GetElapsedTime(now, timestamp).TotalMilliseconds);
  }

  /// <summary>Sets the deadline. A later one than before changes nothing.</summary>
  public void Set(long timestamp)
  {
    var current = Volatile.Read(ref _timestamp);
    while (timestamp < current)
    {
      var previous = Interlocked.CompareExchange(ref _timestamp, timestamp, current);
      if (previous == current)
      {
        return;
      }

      current = previous;
    }
  }
}
