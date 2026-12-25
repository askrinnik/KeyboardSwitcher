namespace KeyboardSwitcher.Core.Tests.Correction;

/// <summary>A clock that moves only when a test wants it.</summary>
internal sealed class FakeTime : TimeProvider
{
  private long _ticks = TimeSpan.TicksPerDay;

  public override long TimestampFrequency => TimeSpan.TicksPerSecond;

  public override long GetTimestamp() => _ticks;

  public void Advance(int milliseconds) => _ticks += milliseconds * TimeSpan.TicksPerMillisecond;
}
