namespace KeyboardSwitcher.App.Tests.Tray;

/// <summary>A clock whose timers run only when a test wants it.</summary>
internal sealed class TimerClock : TimeProvider
{
  private readonly List<ManualTimer> _timers = [];

  /// <summary>The pauses of all timers that were started.</summary>
  public List<TimeSpan> Pauses { get; } = [];

  public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
  {
    var timer = new ManualTimer(this, () => callback(state));
    timer.Change(dueTime, period);
    _timers.Add(timer);
    return timer;
  }

  /// <summary>Runs a timer that waits.</summary>
  /// <returns>False if no timer waits.</returns>
  public bool RunNext() => _timers.Find(timer => timer.IsWaiting) is { } timer && timer.Run();

  private sealed class ManualTimer(TimerClock clock, Action callback) : ITimer
  {
    public bool IsWaiting { get; private set; }

    public bool Run()
    {
      IsWaiting = false;
      callback();
      return true;
    }

    public bool Change(TimeSpan dueTime, TimeSpan period)
    {
      IsWaiting = dueTime != Timeout.InfiniteTimeSpan;
      if (IsWaiting)
      {
        clock.Pauses.Add(dueTime);
      }

      return true;
    }

    public void Dispose() => IsWaiting = false;

    public ValueTask DisposeAsync()
    {
      Dispose();
      return ValueTask.CompletedTask;
    }
  }
}
