using KeyboardSwitcher.App.Logging;
using KeyboardSwitcher.App.Statistics;
using KeyboardSwitcher.App.Telemetry;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Replacement;
using KeyboardSwitcher.Windows.Selection;

namespace KeyboardSwitcher.App.Running;

/// <summary>The engine and the threads around it. This class is the connection between them.</summary>
/// <remarks>
/// <code>
/// focus thread --focus, layout--> input thread with the engine --requests--> replacement thread
///      ^                             |        ^                             selection thread
///      +-- Tab, click, Alt+Shift, ---+        +------------ results ------------+
///             question about the cursor
///
/// events of the engine --> TelemetryEvents --> this class --> log, statistics, interface
/// events of the threads ---------------------> this class --> log, interface
/// </code>
/// </remarks>
internal sealed class ProgramThreads
  : ICorrectionCommands, ICorrectionEvents, IInputEvents, IFocusEvents, IReplacementEvents
{
  private readonly LayoutReader _layouts;
  private readonly WordCorrector? _corrector;
  private readonly ProgramLog _log;
  private readonly StatisticsCollector _statistics;
  private readonly ProgramNotifier _notifier;
  private readonly Action _onLayoutsChanged;
  private readonly TimeProvider _time;
  private readonly InputThread _input;
  private readonly FocusThread _focus;
  private readonly ReplacementThread _replacement;
  private readonly SelectionThread _selection;

  // The input thread never takes it, because a configuration compares all rules.
  private readonly Lock _configurationLock = new();
  private EngineConfiguration _configuration;

  /// <summary>Creates everything. Nothing runs before <see cref="Start"/>.</summary>
  /// <param name="windows">Creates the threads.</param>
  /// <param name="layouts">The layouts, already read with the settings.</param>
  /// <param name="settings">The settings.</param>
  /// <param name="corrector">The corrector, or null without data.</param>
  /// <param name="log">The log.</param>
  /// <param name="telemetry">The export of the telemetry.</param>
  /// <param name="statistics">Counts the corrections.</param>
  /// <param name="notifier">The interface.</param>
  /// <param name="onLayoutsChanged">Called on the focus thread when the installed layouts changed.</param>
  /// <param name="time">The clock of all parts.</param>
  public ProgramThreads(
    IWindowsParts windows,
    LayoutReader layouts,
    AppSettings settings,
    WordCorrector? corrector,
    ProgramLog log,
    TelemetryExport telemetry,
    StatisticsCollector statistics,
    ProgramNotifier notifier,
    Action onLayoutsChanged,
    TimeProvider time)
  {
    _layouts = layouts;
    _corrector = corrector;
    _log = log;
    _statistics = statistics;
    _notifier = notifier;
    _onLayoutsChanged = onLayoutsChanged;
    _time = time;
    _configuration = new(settings, layouts.Current.Working, corrector);
    ReportConflicts(before: 0);

    var engine = new CorrectionEngine(
      _configuration, this, new TelemetryEvents(this, () => telemetry.Settings, time), time);

    // The engine reports only changes, and missing data is there from the beginning.
    OnObstaclesChanged(engine.Obstacles);
    _input = windows.CreateInput(engine, this, this, time);
    _focus = windows.CreateFocus(layouts, settings.Layouts, this, time);
    _replacement = windows.CreateReplacement(layouts, () => _focus.Current, this, time);
    _selection = windows.CreateSelection(layouts, () => _focus.Current, this, time);
  }

  /// <summary>Starts the threads and returns when the hook works. The hook is the last step.</summary>
  /// <exception cref="System.ComponentModel.Win32Exception">
  /// Windows did not install the hook. The other threads run, so the layout and the settings are still shown.
  /// </exception>
  public void Start()
  {
    _replacement.Start(_input);
    _selection.Start(_input);
    _focus.Start();
    _input.Start(WarmUp);
    _notifier.Change(state => state with { IsHookInstalled = true });
  }

  /// <summary>Replaces the snapshots of the engine and of the focus thread (FR-84).</summary>
  public void ChangeSettings(AppSettings settings)
  {
    Configure(settings);
    _focus.ChangeSettings(settings.Layouts);
  }

  /// <summary>
  /// Removes the hook, sends the held keys, restores the clipboard and ends the threads. Each thread has its own limit.
  /// </summary>
  public void Stop()
  {
    // It sends its held keys at the end, so the replacement has to exist until then.
    _input.Dispose();
    _replacement.Dispose();
    _selection.Dispose();
    _focus.Dispose();
  }

  public void Replace(ReplacementRequest request) => _replacement.Replace(request);

  public void ConvertSelection(SelectionRequest request) => _selection.ConvertSelection(request);

  public void Replay(ReplayRequest request) => _replacement.Replay(request);

  public void Release(ReadOnlyMemory<KeyEvent> keys) => _replacement.Release(keys);

  public void AskAboutCursor(long question) => _focus.AskAboutCursor(question);

  public void OfferRule(RuleOffer offer) => _notifier.Offer(offer);

  public void OnDecision(DecisionReport report) => _log.OnDecision(report);

  public void OnCorrection(CorrectionReport report)
  {
    _log.OnCorrection(report);
    _statistics.Count(report);
    _notifier.Report(report);
  }

  public void OnBufferReset(BufferResetReason reason) => _log.OnBufferReset(reason);

  public void OnObstaclesChanged(AutoCorrectionObstacles obstacles)
  {
    _log.OnObstaclesChanged(obstacles);
    _notifier.Change(state => state with { Obstacles = obstacles });
  }

  public void OnHookReinstalled()
  {
    _log.OnHookReinstalled();
    _notifier.Change(state => state with { IsHookInstalled = true });
    _notifier.SetProblem(ProgramProblem.HookNotInstalled, exists: false);
  }

  public void OnFocusMayMove() => _focus.ExpectChange();

  public void OnLayoutMayChange() => _focus.ExpectLayoutChange();

  public void OnProblem(InputProblem problem, Type? exceptionType)
  {
    _log.OnProblem(problem, exceptionType);
    if (problem == InputProblem.HookNotInstalled && _notifier.State is { IsHookInstalled: true })
    {
      _notifier.Change(state => state with { IsHookInstalled = false });
      _notifier.SetProblem(ProgramProblem.HookNotInstalled, exists: true);
    }
  }

  public void OnFocusChanged(FocusSnapshot focus, LayoutReading layout)
  {
    _input.Post(engine => engine.ChangeFocus(focus, layout.ObservedAt));
    _notifier.SetActiveLayout(layout.Installed);
  }

  public void OnLayoutRead(LayoutReading layout)
  {
    _input.Post(engine => engine.ChangeLayout(layout.Active, layout.ObservedAt));
    _notifier.SetActiveLayout(layout.Installed);
  }

  public void OnCursorFound(long question, CursorPlace place) =>
    _input.Post(engine => engine.LearnCursorPlace(question, place));

  public void OnLayoutsChanged(LayoutSnapshot layouts)
  {
    Configure(settings: null);
    _log.OnLayoutsChanged(layouts);
    _notifier.SetLayouts(layouts);
    _onLayoutsChanged();
  }

  public void OnProblem(FocusProblem problem, Type? exceptionType) => _log.OnProblem(problem, exceptionType);

  public void OnProblem(ReplacementProblem problem, Type? exceptionType) => _log.OnProblem(problem, exceptionType);

  /// <summary>Gives the engine the settings and the layouts of this moment.</summary>
  /// <param name="settings">The new settings, or null if only the layouts changed.</param>
  private void Configure(AppSettings? settings)
  {
    // Two threads can come at the same time. The last one to come sees the changes of both.
    lock (_configurationLock)
    {
      var before = _configuration.RuleConflicts.Count;
      var configuration = new EngineConfiguration(
        settings ?? _configuration.Settings, _layouts.Current.Working, _corrector);
      _configuration = configuration;
      _input.Post(engine => engine.Configure(configuration));
      ReportConflicts(before);
    }
  }

  private void ReportConflicts(int before)
  {
    var count = _configuration.RuleConflicts.Count;
    if (count > before)
    {
      _log.OnRulesInConflict(count);
    }

    _notifier.SetProblem(ProgramProblem.RulesInConflict, exists: count > 0);
  }

  private void WarmUp()
  {
    try
    {
      EngineWarmUp.Run(_configuration, _time);
    }
    catch (Exception exception)
    {
      // Only the first decision will be slower. The engine handles its own errors.
      _log.OnProblem(InputProblem.HandlerFailed, exception.GetType());
    }
  }
}
