using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Statistics;

namespace KeyboardSwitcher.App.Statistics;

/// <summary>Counts the corrections while the user allows it (FR-113), with and without telemetry.</summary>
/// <remarks>
/// <code>
/// input thread --> numbers in memory --every 5 minutes, at the end, when it is turned off--> file
///                        |                                                                    |
///                        +------------------------ Read: both together -----------------------+
/// </code>
/// </remarks>
internal sealed class StatisticsCollector : IDisposable
{
  /// <summary>How much can be lost if the process ends unexpectedly.</summary>
  internal static readonly TimeSpan SaveInterval = TimeSpan.FromMinutes(5);

  /// <summary>The limit for the last access to the file, because Windows does not wait long at the end of the session.</summary>
  internal static readonly TimeSpan EndTime = TimeSpan.FromMilliseconds(500);

  private readonly StatisticsStore _store;
  private readonly TimeProvider _time;
  private readonly Action<StatisticsProblem> _onProblem;
  private readonly ITimer _timer;

  // Held during an access to the file, so the input thread never takes it.
  private readonly Lock _fileLock = new();
  private StatisticsProblem _problem;
  private bool _wasDamaged;

  // Held only while some numbers change, also by the input thread.
  private readonly Lock _countLock = new();
  private List<DayCounts> _unsaved = [];

  private volatile bool _isOn;

  /// <summary>Creates the collector. It counts nothing before <see cref="ChangeSettings"/>.</summary>
  /// <param name="folder">The program folder.</param>
  /// <param name="time">The clock, also for the local day.</param>
  /// <param name="onProblem">Gets each new problem with the file, on the thread that found it.</param>
  public StatisticsCollector(string folder, TimeProvider time, Action<StatisticsProblem> onProblem)
  {
    _store = new(folder);
    _time = time;
    _onProblem = onProblem;
    _timer = time.CreateTimer(_ => Save(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
  }

  private DateOnly Today => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

  /// <summary>Turns the collection on or off. What is already counted gets into the file and stays there (FR-114).</summary>
  public void ChangeSettings(bool isOn)
  {
    if (isOn == _isOn)
    {
      return;
    }

    _isOn = isOn;
    var interval = isOn ? SaveInterval : Timeout.InfiniteTimeSpan;
    _timer.Change(interval, interval);
    if (!isOn)
    {
      Save();
    }
  }

  /// <summary>Counts a correction. It only changes numbers in memory, so the input thread can call it (NFR-2).</summary>
  public void Count(in CorrectionReport report)
  {
    if (_isOn && CorrectionCounts.Of(report) is var counts && counts != default)
    {
      Keep(new(Today, counts));
    }
  }

  /// <summary>Reads the file and adds what is not in it yet. It uses the disk.</summary>
  public StatisticsReading Read()
  {
    lock (_fileLock)
    {
      var (history, problem) = _store.Load();
      DayCounts[] unsaved;
      lock (_countLock)
      {
        unsaved = [.. _unsaved];
      }

      // A file that cannot be written can often still be read, and after damage a new file is fine.
      var shown = (problem, _problem) switch
      {
        (StatisticsProblem.None, StatisticsProblem.NoAccess) => StatisticsProblem.NoAccess,
        (StatisticsProblem.None, _) when _wasDamaged => StatisticsProblem.Damaged,
        _ => problem,
      };
      return new(history.Add(unsaved), Today, shown);
    }
  }

  /// <summary>Deletes all numbers, in memory and on the disk (FR-114). The collection stays on or off.</summary>
  /// <returns>False if a file could not be deleted.</returns>
  public bool Delete()
  {
    lock (_fileLock)
    {
      lock (_countLock)
      {
        _unsaved = [];
      }

      if (!_store.Delete())
      {
        return false;
      }

      _wasDamaged = false;
      _problem = StatisticsProblem.None;
      return true;
    }
  }

  /// <summary>Writes the last numbers, in at most <see cref="EndTime"/>. Nothing is counted afterwards.</summary>
  public void Dispose()
  {
    _isOn = false;
    _timer.Dispose();

    // On a thread of its own, because the disk can hang. Then the last minutes are lost.
    var writer = new Thread(Save) { Name = "Statistics", IsBackground = true };
    writer.Start();
    writer.Join(EndTime);
  }

  private void Save()
  {
    lock (_fileLock)
    {
      List<DayCounts> days;
      lock (_countLock)
      {
        if (_unsaved.Count == 0)
        {
          return;
        }

        (days, _unsaved) = (_unsaved, []);
      }

      var problem = _store.Add(days, Today);
      if (problem is StatisticsProblem.NewerVersion or StatisticsProblem.NoAccess)
      {
        days.ForEach(Keep);
      }

      _wasDamaged |= problem == StatisticsProblem.Damaged;
      if (problem != _problem)
      {
        _problem = problem;
        if (problem != StatisticsProblem.None)
        {
          _onProblem(problem);
        }
      }
    }
  }

  private void Keep(DayCounts day)
  {
    lock (_countLock)
    {
      // There is mostly one day, and after midnight a second one until the next access to the file. A search with a
      // lambda would allocate memory for each correction.
      for (var i = 0; i < _unsaved.Count; i++)
      {
        if (_unsaved[i].Day == day.Day)
        {
          _unsaved[i] = day with { Counts = _unsaved[i].Counts + day.Counts };
          return;
        }
      }

      _unsaved.Add(day);
    }
  }
}
