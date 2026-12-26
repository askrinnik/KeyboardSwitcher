using System.Threading.Channels;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Windows.Layouts;

namespace KeyboardSwitcher.App.Running;

/// <summary>
/// Keeps the state for the interface and passes the events on. All methods return at once, so the input thread can call
/// them (NFR-2).
/// </summary>
internal sealed class ProgramNotifier : IDisposable
{
  private readonly IProgramEvents _events;
  private readonly Action<Exception> _onFailure;
  private readonly Channel<Action> _queue =
    Channel.CreateUnbounded<Action>(new UnboundedChannelOptions { SingleReader = true });

  private readonly Lock _lock = new();
  private volatile ProgramState? _state;
  private readonly HashSet<ProgramProblem> _problems = [];
  private volatile bool _isClosed;

  public ProgramNotifier(IProgramEvents events, Action<Exception> onFailure)
  {
    _events = events;
    _onFailure = onFailure;
    _ = Task.Run(RunAsync);
  }

  /// <summary>The current state, or null before <see cref="Begin"/>.</summary>
  public ProgramState? State => _state;

  /// <summary>Sets the first state.</summary>
  public void Begin(ProgramState state)
  {
    lock (_lock)
    {
      _state = state;
      Add(() => _events.OnStateChanged(state));
    }
  }

  /// <summary>Changes the state. Nothing is reported if it stays the same.</summary>
  public void Change(Func<ProgramState, ProgramState> change)
  {
    // The lock is held only for moments. It keeps the reports in the order of the changes.
    lock (_lock)
    {
      if (_state is { } before && change(before) is var after && after != before)
      {
        _state = after;
        Add(() => _events.OnStateChanged(after));
      }
    }
  }

  /// <summary>Reports the layout of the active window. It comes several times in a second and is mostly the same.</summary>
  public void SetActiveLayout(InstalledLayout? layout)
  {
    if (layout is not null && layout != _state?.ActiveLayout)
    {
      Change(state => state with { ActiveLayout = layout });
    }
  }

  /// <summary>Reports the layouts and the problems with them.</summary>
  public void SetLayouts(LayoutSnapshot layouts)
  {
    Change(state => state with { Layouts = layouts });
    WorkingLayoutStatus[] statuses = [layouts.Russian.Status, layouts.English.Status];
    SetProblem(ProgramProblem.LayoutRemoved, statuses.Contains(WorkingLayoutStatus.NotInstalled));
    SetProblem(
      ProgramProblem.LayoutNotChosen,
      statuses.Any(status => status is WorkingLayoutStatus.NoCandidate or WorkingLayoutStatus.SeveralCandidates));
  }

  /// <summary>Tells whether a problem exists. Only a change is reported.</summary>
  public void SetProblem(ProgramProblem problem, bool exists)
  {
    lock (_lock)
    {
      if (exists && _problems.Add(problem))
      {
        Add(() => _events.OnProblem(problem));
      }
      else if (!exists && _problems.Remove(problem))
      {
        Add(() => _events.OnProblemSolved(problem));
      }
    }
  }

  public void Report(CorrectionReport report) => Add(() => _events.OnCorrection(report));

  public void Offer(RuleOffer offer) => Add(() => _events.OnRuleOffered(offer));

  public void RequestSettings() => Add(_events.OnSettingsRequested);

  /// <summary>
  /// Ends the reports. It does not wait for one that is running: that one can wait for the thread of the windows, which
  /// waits here.
  /// </summary>
  public void Dispose()
  {
    _isClosed = true;
    _queue.Writer.TryComplete();
  }

  private void Add(Action report) => _queue.Writer.TryWrite(report);

  private async Task RunAsync()
  {
    await foreach (var report in _queue.Reader.ReadAllAsync())
    {
      if (_isClosed)
      {
        return;
      }

      try
      {
        report();
      }
      catch (Exception exception)
      {
        _onFailure(exception);
      }
    }
  }
}
