namespace KeyboardSwitcher.App.Running;

/// <summary>
/// Looks for Punto Switcher (FR-101). A single look at the start is not enough: after the logon Windows starts both
/// programs in any order, and the user can also end or start it later.
/// </summary>
internal sealed class PuntoSwitcherWatch : IDisposable
{
  /// <summary>The name of its program file.</summary>
  public const string ProcessName = "punto";

  private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

  private readonly IWindowsParts _windows;
  private readonly Action<bool> _onChanged;
  private readonly ITimer _timer;
  private int _wasRunning;

  /// <summary>Starts to look, at once and then every minute, on a thread of the thread pool.</summary>
  /// <param name="windows">Knows the running programs.</param>
  /// <param name="onChanged">Called with true when it runs, and with false when it has ended.</param>
  /// <param name="time">The clock.</param>
  public PuntoSwitcherWatch(IWindowsParts windows, Action<bool> onChanged, TimeProvider time)
  {
    _windows = windows;
    _onChanged = onChanged;
    _timer = time.CreateTimer(_ => Look(), null, TimeSpan.Zero, Interval);
  }

  public void Dispose() => _timer.Dispose();

  internal void Look()
  {
    var isRunning = _windows.IsProcessRunning(ProcessName);
    if (Interlocked.Exchange(ref _wasRunning, isRunning ? 1 : 0) != (isRunning ? 1 : 0))
    {
      _onChanged(isRunning);
    }
  }
}
