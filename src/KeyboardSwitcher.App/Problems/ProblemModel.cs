using KeyboardSwitcher.App.Messages;
using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.App.Settings;

namespace KeyboardSwitcher.App.Problems;

/// <summary>Tells the user about problems: in a small window once, and in the menu of the tray icon until the answer.</summary>
/// <remarks>
/// <code>
/// problem --> menu
///    |
///    +--> 5 s, solved meanwhile? --> place free? --> window for 30 s with the most important new problem
///                                      |               and the number of the others in the menu
///                                      +-- no: ask again every 10 s
///
/// a button, a click in the menu, or the end of the problem --> gone from the window and from the menu
/// </code>
/// So many problems make one window and not a queue. The caller reports a problem again only after it was solved.
/// </remarks>
/// <param name="changes">The settings.</param>
/// <param name="open">Opens the place where a problem can be solved.</param>
/// <param name="isSettingsOpen">Whether the settings window is open. It tells some problems itself.</param>
/// <param name="corner">The place of the window.</param>
/// <param name="post">Runs something later on the thread of the windows.</param>
/// <param name="time">The clock.</param>
internal sealed class ProblemModel(
  SettingsChanges changes,
  Action<ProblemPlace> open,
  Func<bool> isSettingsOpen,
  MessageCorner corner,
  Action<Action> post,
  TimeProvider time)
  : MessageModel(changes, corner, post, time)
{
  /// <summary>
  /// Some problems solve themselves, for example at the logon, when Windows is not ready yet. Together with the first one
  /// also come the others of the start.
  /// </summary>
  internal static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(5);

  /// <summary>The pause between two questions whether the window may appear.</summary>
  internal static readonly TimeSpan RetryTime = TimeSpan.FromSeconds(10);

  /// <summary>Longer than for an offer, because the texts are longer.</summary>
  internal static readonly TimeSpan ShowTime = TimeSpan.FromSeconds(30);

  /// <summary>First what stops everything, then what stops a part, then what only the user can know to be harmless.</summary>
  private static readonly ProgramProblem[] ByImportance =
  [
    ProgramProblem.HookNotInstalled,
    ProgramProblem.LayoutNotChosen,
    ProgramProblem.LayoutRemoved,
    ProgramProblem.DataNotLoaded,
    ProgramProblem.PuntoSwitcherRunning,
    ProgramProblem.SettingsNotLoaded,
    ProgramProblem.SettingsNotSaved,
    ProgramProblem.SettingsIncomplete,
    ProgramProblem.RulesInConflict,
  ];

  private readonly HashSet<ProgramProblem> _all = [];

  // No window has told them yet.
  private readonly HashSet<ProgramProblem> _new = [];
  private ProgramProblem? _shown;

  /// <summary>The problems for the menu, the most important one first.</summary>
  public IReadOnlyList<ProgramProblem> Open => [.. ByImportance.Where(_all.Contains)];

  public override string Title => Shown?.Title ?? "";

  public override string Text =>
    Shown is not { } message ? ""
    : _all.Count == 1 ? message.Text
    : $"{message.Text}\n\n{Texts.ProblemOthers(_all.Count - 1)}";

  public override string Announcement => HasAccept ? $"{Title}. {Text} {Texts.MessageMenuHint}" : $"{Title}. {Text}";

  public override bool HasAccept => Shown is { Place: not ProblemPlace.None };

  public override string AcceptName => Shown?.AcceptName ?? "";

  public override string DeclineName => Texts.MessageClose;

  protected override TimeSpan WindowTime => ShowTime;

  private ProblemMessage? Shown => _shown is { } problem ? ProblemMessage.From(problem, Texts) : null;

  /// <summary>Tells a problem that did not exist before.</summary>
  public void Report(ProgramProblem problem)
  {
    if (IsEnded || !_all.Add(problem))
    {
      return;
    }

    if (!IsWindowShown)
    {
      if (_new.Count == 0)
      {
        StartTimer(SettleTime);
      }

      _new.Add(problem);
    }

    OnPropertyChanged("");
  }

  /// <summary>Forgets a problem that does not exist any more.</summary>
  public void Solve(ProgramProblem problem) => Remove(problem);

  /// <summary>Opens the place where the user can solve a problem, if there is one, and forgets it.</summary>
  public void Answer(ProgramProblem problem)
  {
    Remove(problem);
    if (ProblemMessage.From(problem, Texts).Place is var place and not ProblemPlace.None)
    {
      open(place);
    }
  }

  public override void Dispose()
  {
    _all.Clear();
    _new.Clear();
    _shown = null;
    base.Dispose();
  }

  protected override void OnAccept()
  {
    if (_shown is { } problem)
    {
      Answer(problem);
    }
  }

  protected override void OnDecline()
  {
    if (_shown is { } problem)
    {
      Remove(problem);
    }
  }

  protected override void OnTime()
  {
    if (IsWindowShown)
    {
      _shown = null;
      HideWindow();
      StopTimer();
      OnPropertyChanged("");
      return;
    }

    if (isSettingsOpen())
    {
      // It shows the first one in every section, and at the first start it opens with the second one.
      _new.Remove(ProgramProblem.SettingsNotSaved);
      _new.Remove(ProgramProblem.LayoutNotChosen);
    }

    if (_new.Count > 0)
    {
      if (TryShowWindow())
      {
        _shown = ByImportance.First(_new.Contains);
        _new.Clear();
        OnPropertyChanged("");
      }
      else
      {
        StartTimer(RetryTime);
      }
    }
  }

  private void Remove(ProgramProblem problem)
  {
    if (!_all.Remove(problem))
    {
      return;
    }

    if (_new.Remove(problem) && _new.Count == 0)
    {
      StopTimer();
    }

    if (_shown == problem)
    {
      _shown = null;
      HideWindow();
      StopTimer();
    }

    OnPropertyChanged("");
  }
}
