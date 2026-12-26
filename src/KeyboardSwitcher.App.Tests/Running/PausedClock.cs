namespace KeyboardSwitcher.App.Tests.Running;

/// <summary>The real clock, but a test can stop its timestamps while it waits for something with a limit.</summary>
internal sealed class PausedClock : TimeProvider
{
  private readonly Lock _lock = new();
  private long _pausedAt;
  private long _missing;
  private bool _isPaused;

  public override long GetTimestamp()
  {
    lock (_lock)
    {
      return _isPaused ? _pausedAt : base.GetTimestamp() - _missing;
    }
  }

  public void Pause()
  {
    lock (_lock)
    {
      _pausedAt = GetTimestamp();
      _isPaused = true;
    }
  }

  /// <summary>Goes on from the moment of the pause.</summary>
  public void Continue()
  {
    lock (_lock)
    {
      if (_isPaused)
      {
        _missing = base.GetTimestamp() - _pausedAt;
        _isPaused = false;
      }
    }
  }
}
