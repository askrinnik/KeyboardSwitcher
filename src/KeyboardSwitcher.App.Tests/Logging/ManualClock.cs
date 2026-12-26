namespace KeyboardSwitcher.App.Tests.Logging;

/// <summary>A clock in UTC that moves only when a test wants it.</summary>
internal sealed class ManualClock : TimeProvider
{
  private long _ticks = new DateTime(2026, 12, 25, 10, 30, 0, DateTimeKind.Utc).Ticks;

  public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

  public override long TimestampFrequency => TimeSpan.TicksPerSecond;

  public override long GetTimestamp() => Interlocked.Read(ref _ticks);

  public override DateTimeOffset GetUtcNow() => new(GetTimestamp(), TimeSpan.Zero);

  public void Advance(TimeSpan time) => Interlocked.Add(ref _ticks, time.Ticks);
}
