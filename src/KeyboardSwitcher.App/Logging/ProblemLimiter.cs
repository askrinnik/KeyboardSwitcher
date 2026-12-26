namespace KeyboardSwitcher.App.Logging;

/// <summary>
/// Lets the same problem into the log only once a minute and counts the others. A failure that comes with every key would
/// otherwise fill the log, and the times of the entries would tell the rhythm of the typing (compare TEL-3).
/// </summary>
internal sealed class ProblemLimiter(TimeProvider time)
{
  public static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

  private readonly Lock _lock = new();
  private readonly Dictionary<(Enum Problem, Type? Error), (long Time, int Hidden)> _last = [];

  /// <summary>Decides about one problem.</summary>
  /// <param name="problem">The problem.</param>
  /// <param name="error">The type of the error. Another type is another problem.</param>
  /// <param name="hidden">How often the problem came since its last entry.</param>
  /// <returns>Whether the problem gets an entry.</returns>
  public bool TryPass(Enum problem, Type? error, out int hidden)
  {
    var now = time.GetTimestamp();
    lock (_lock)
    {
      hidden = 0;
      if (_last.TryGetValue((problem, error), out var last))
      {
        hidden = last.Hidden;
        if (time.GetElapsedTime(last.Time, now) < Interval)
        {
          _last[(problem, error)] = last with { Hidden = hidden + 1 };
          return false;
        }
      }

      _last[(problem, error)] = (now, 0);
      return true;
    }
  }
}
