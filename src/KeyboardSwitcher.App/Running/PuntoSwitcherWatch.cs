namespace KeyboardSwitcher.App.Running;

/// <summary>
/// Looks for Punto Switcher (FR-101) until it is found once. A single look at the start is not enough: after the logon
/// Windows starts both programs in any order.
/// </summary>
internal sealed class PuntoSwitcherWatch : IDisposable
{
  /// <summary>The name of its program file.</summary>
  public const string ProcessName = "punto";

  private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

  private readonly IWindowsParts _windows;
  private readonly Action _onFound;
  private readonly ITimer _timer;
  private int _isFound;

  /// <summary>Starts to look, at once and then every minute, on a thread of the thread pool.</summary>
  public PuntoSwitcherWatch(IWindowsParts windows, Action onFound, TimeProvider time)
  {
    _windows = windows;
    _onFound = onFound;
    _timer = time.CreateTimer(_ => Look(), null, TimeSpan.Zero, Interval);
  }

  public void Dispose() => _timer.Dispose();

  internal void Look()
  {
    if (Volatile.Read(ref _isFound) == 0
      && _windows.IsProcessRunning(ProcessName)
      && Interlocked.Exchange(ref _isFound, 1) == 0)
    {
      _onFound();
    }
  }
}
