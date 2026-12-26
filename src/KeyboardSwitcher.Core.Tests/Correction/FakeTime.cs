namespace KeyboardSwitcher.Core.Tests.Correction;

/// <summary>A clock that moves only when a test wants it, also from another thread.</summary>
internal sealed class FakeTime : TimeProvider
{
  private long _ticks = TimeSpan.TicksPerDay;

  public override long TimestampFrequency => TimeSpan.TicksPerSecond;

  public override long GetTimestamp() => Volatile.Read(ref _ticks);

  public void Advance(int milliseconds) =>
    Interlocked.Add(ref _ticks, milliseconds * TimeSpan.TicksPerMillisecond);
}
