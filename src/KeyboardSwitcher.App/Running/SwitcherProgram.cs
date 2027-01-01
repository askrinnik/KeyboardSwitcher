using System.ComponentModel;
using System.Diagnostics;
using KeyboardSwitcher.App.Logging;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Sounds;
using KeyboardSwitcher.App.Statistics;
using KeyboardSwitcher.App.Telemetry;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Startup;
using Microsoft.Extensions.Logging;

namespace KeyboardSwitcher.App.Running;

/// <summary>
/// The whole program without its windows: it creates, connects, changes and ends all parts. The interface controls it
/// with the methods and follows it with <see cref="IProgramEvents"/>.
/// </summary>
/// <remarks>
/// <code>
/// start                      failure
/// 1. mark of the instance    another one runs: it is asked to open its settings, and nothing starts
/// 2. settings                the defaults apply; the interface is told
/// 3. log                     the program works without it
/// 4. telemetry               the program works without it
/// 5. data                    no automatic correction; the hotkeys work; the interface is told
/// 6. layouts                 no correction until they are there; the interface is told
/// 7. focus, first decision   the regular check goes on; the first decision is slower
/// 8. keyboard hook           nothing is corrected; the interface is told
/// 9. requests of a second    a second start has no visible effect
///    start for the settings
///
/// end                        limit
/// 1. hook, held keys, replacement, clipboard, focus    1.5 s together, also if a thread hangs
/// 2. statistics                                        0.5 s, only if the disk does not answer
/// 3. telemetry                                         1 s
/// 4. log                                               2 s, only if the disk does not answer
/// </code>
/// Windows ends a program without a visible window 5 seconds after it announced the end of the session.
/// </remarks>
public sealed class SwitcherProgram : IDisposable
{
  internal const string InstanceName = "KeyboardSwitcher.Instance";

  /// <summary>The limit for the end of the threads.</summary>
  internal static readonly TimeSpan ThreadsTime = TimeSpan.FromSeconds(1.5);

  // The start and a change of the settings hold the lock for the time of some files.
  private static readonly TimeSpan LockTime = TimeSpan.FromMilliseconds(500);

  private readonly string _folder;
  private readonly IWindowsParts _windows;
  private readonly TimeProvider _time;
  private readonly string _instanceName;
  private readonly SettingsStore _store;
  private readonly ProgramNotifier _notifier;
  private readonly StatisticsCollector _statistics;

  // For the start, the settings and the end. The threads of the program never wait for it.
  private readonly Lock _lock = new();
  private volatile bool _isStopRequested;
  private int _isStopped;

  private ProgramInstance? _instance;
  private volatile AppSettings _settings = AppSettings.Default;
  private bool _mayChooseLayouts;
  private volatile bool _isFirstStart;
  private LogFiles? _files;
  private LoggerFactory? _loggers;
  private volatile ProgramLog? _log;
  private volatile UnhandledErrors? _errors;
  private TelemetryExport? _telemetry;
  private volatile ProgramThreads? _threads;
  private PuntoSwitcherWatch? _punto;

  /// <summary>Creates the program. Nothing happens before <see cref="Start"/>.</summary>
  /// <param name="folder">The program folder with the data, the settings and the log.</param>
  /// <param name="events">The interface.</param>
  public SwitcherProgram(string folder, IProgramEvents events)
    : this(folder, events, new WindowsParts(), TimeProvider.System, InstanceName)
  {
  }

  internal SwitcherProgram(
    string folder, IProgramEvents events, IWindowsParts windows, TimeProvider time, string instanceName)
  {
    ArgumentNullException.ThrowIfNull(folder);
    ArgumentNullException.ThrowIfNull(events);

    _folder = folder;
    _windows = windows;
    _time = time;
    _instanceName = instanceName;
    _store = new(folder);
    _notifier = new(events, OnInterfaceError);
    _statistics = new(folder, time, problem => _log?.OnStatisticsProblem(problem));
  }

  /// <summary>Gets the errors that end the process. It is null before the log exists.</summary>
  internal UnhandledErrors? Errors => _errors;

  /// <summary>The current state, or null while the start has not read the settings and the layouts.</summary>
  public ProgramState? State => _notifier.State;

  /// <summary>Whether the user has to choose the layouts at the first start, which has no settings file yet (FR-2).</summary>
  public bool MustChooseLayouts => _isFirstStart && State is { Layouts.Working: null };

  /// <summary>
  /// Starts everything and returns when the hook works. It takes some tenths of a second, with telemetry up to a second
  /// more, so it is not for the thread of the windows.
  /// </summary>
  /// <returns>
  /// False if the program already runs in this user session (FR-100), or if the end was requested meanwhile. A failure
  /// of a part is no error here, see <see cref="ProgramProblem"/>.
  /// </returns>
  public bool Start()
  {
    lock (_lock)
    {
      if (_isStopRequested)
      {
        return false;
      }

      if (_instance is not null)
      {
        throw new InvalidOperationException("The program was started already.");
      }

      _instance = new(_instanceName);
      if (!_instance.IsOnlyOne)
      {
        if (_instance.CanRequestSettings)
        {
          // Before the request, because the window can open at once.
          _windows.PassForegroundToFirstInstance();
          _instance.RequestSettings();
        }

        return false;
      }

      var trace = new StartupTrace(_time);
      var log = StartLog(trace.Measure(StartupOperation.LoadSettings, _store.Load));
      var telemetry = _telemetry = new TelemetryExport(_settings.Telemetry);
      _loggers!.AddProvider(telemetry);

      var corrector = trace.Measure(
        StartupOperation.LoadDictionaries, () => LanguageData.TryLoad(_folder, log));
      if (corrector is null)
      {
        _notifier.SetProblem(ProgramProblem.DataNotLoaded, exists: true);
      }

      var layouts = ReadLayouts(log);
      if (_isStopRequested)
      {
        return false;
      }

      var threads = _threads = new(
        _windows, layouts, _settings, corrector, log, telemetry, _statistics, _notifier, OnLayoutsChanged, _time);
      trace.Measure(StartupOperation.InstallHook, () => StartThreads(threads, log));
      trace.Complete(log.OnStarted);
      _punto = new(_windows, OnPuntoSwitcherChanged, _time);
      if (_isStopRequested)
      {
        // The end did not wait for this start.
        _punto.Dispose();
        threads.Stop();
        return false;
      }

      // Not earlier: the window needs the settings. A request that came meanwhile waits in the signal.
      _instance.Listen(OnSettingsRequested);
      return true;
    }
  }

  /// <summary>
  /// Changes the settings in all parts without a restart and saves them (FR-84). It writes a file, so it takes some
  /// milliseconds. It can be called on every thread except the ones of the keyboard.
  /// </summary>
  /// <param name="change">
  /// Gets the current settings and returns the new ones. The program itself changes settings too, so an older copy must
  /// not come back as a whole.
  /// </param>
  /// <returns>
  /// Null after a success. After a failure the settings apply until the end of the program, and the interface also gets
  /// <see cref="ProgramProblem.SettingsNotSaved"/>.
  /// </returns>
  public SettingsSaveError? ChangeSettings(Func<AppSettings, AppSettings> change)
  {
    ArgumentNullException.ThrowIfNull(change);

    lock (_lock)
    {
      if (_isStopRequested)
      {
        return null;
      }

      if (_threads is not { } threads || _log is not { } log)
      {
        throw new InvalidOperationException("The program does not run.");
      }

      var before = _settings;
      var after = change(before);
      if (after == before)
      {
        return null;
      }

      _settings = after;
      if (before with { Window = after.Window } == after)
      {
        // Only the size of the window, which no other part needs.
        _notifier.Change(state => state with { Settings = after });
        return Save(after, log, isQuiet: true);
      }

      if (after.Log != before.Log)
      {
        _files!.ChangeSettings(after.Log);
      }

      if (after.Telemetry != before.Telemetry)
      {
        _telemetry!.ChangeSettings(after.Telemetry);
      }

      _statistics.ChangeSettings(after.IsStatisticsOn);
      threads.ChangeSettings(after);
      _notifier.Change(state => state with { Settings = after });
      log.OnSettingsChanged(before, after);
      return Save(after, log);
    }
  }

  /// <summary>Reads the statistics, also while nothing is counted. It uses the disk, so it is not for the thread of the windows.</summary>
  internal StatisticsReading ReadStatistics() => _statistics.Read();

  /// <summary>Deletes all statistics (FR-114). It uses the disk, so it is not for the thread of the windows.</summary>
  /// <returns>False if a file could not be deleted.</returns>
  internal bool DeleteStatistics() => _statistics.Delete();

  /// <summary>
  /// Logs an error of the thread of the windows that no code handled. Without a handler the process ends afterwards.
  /// </summary>
  public void OnInterfaceError(Exception exception) => _errors?.OnInterfaceError(exception);

  /// <summary>Logs that a sound cannot be used.</summary>
  public void OnSoundProblem(SoundEvent sound, SoundProblem problem) => _log?.OnSoundProblem(sound, problem);

  /// <summary>Logs that the first menu can open without a delay now.</summary>
  public void OnMenuPrepared() => _log?.OnMenuPrepared(GetTimeSinceProcessStart());

  /// <summary>Logs how long the menu needed to open.</summary>
  internal void OnMenuOpened(MenuOpening opening) => _log?.OnMenuOpened(opening);

  /// <summary>Logs what happened with the path of the autostart.</summary>
  public void OnAutostartChecked(AutostartCorrection correction) => _log?.OnAutostartChecked(correction);

  /// <summary>
  /// Ends everything in at most 5 seconds: the keyboard is free, the held keys are sent, the clipboard has its old
  /// content, and the log is complete. It can be called at any time and on every thread, also for the end of the session.
  /// </summary>
  public void Dispose()
  {
    _isStopRequested = true;
    var isLocked = _lock.TryEnter(LockTime);
    try
    {
      if (Interlocked.Exchange(ref _isStopped, 1) == 0)
      {
        Stop();
      }
    }
    finally
    {
      if (isLocked)
      {
        _lock.Exit();
      }
    }
  }

  private ProgramLog StartLog(SettingsLoadResult loaded)
  {
    _settings = loaded.Settings;
    _isFirstStart = loaded.Status == SettingsLoadStatus.NoFile;

    // The defaults must not replace a file that could be read the next time, or one of a newer version.
    _mayChooseLayouts = loaded.Status is not (SettingsLoadStatus.Unreadable or SettingsLoadStatus.NewerVersion);

    _files = new(_folder, _settings.Log, _time);
    _loggers = new([_files]);
    var log = _log = new(_loggers.CreateLogger("KeyboardSwitcher"), _time);
    _errors = new(log, _files, Dispose, _windows.EndProcess);
    log.OnSettingsLoaded(loaded);
    _statistics.ChangeSettings(_settings.IsStatisticsOn);
    if (loaded.Status is SettingsLoadStatus.Damaged or SettingsLoadStatus.Unreadable)
    {
      _notifier.SetProblem(ProgramProblem.SettingsNotLoaded, exists: true);
    }
    else if (loaded.Problems.Count > 0)
    {
      _notifier.SetProblem(ProgramProblem.SettingsIncomplete, exists: true);
    }

    return log;
  }

  private LayoutReader ReadLayouts(ProgramLog log)
  {
    var layouts = _windows.CreateLayouts(_settings.Layouts, _time);
    var chosen = ChooseLayouts(_settings, layouts.Current);
    if (chosen != _settings)
    {
      log.OnSettingsChanged(_settings, chosen);
      _settings = chosen;
      layouts.Refresh(chosen.Layouts);
      Save(chosen, log);
    }

    log.OnLayoutsChanged(layouts.Current);
    _notifier.Begin(new(_settings, layouts.Current, null, default, IsHookInstalled: false));
    _notifier.SetLayouts(layouts.Current);
    return layouts;
  }

  /// <summary>
  /// Writes the automatic choice into the settings (FR-2). Otherwise a layout that the user adds later would make it
  /// ambiguous, and the correction would stop.
  /// </summary>
  private AppSettings ChooseLayouts(AppSettings settings, LayoutSnapshot layouts) =>
    _mayChooseLayouts
    && LayoutSettings.TryCreate(
      settings.Layouts.Russian ?? FindReady(layouts.Russian),
      settings.Layouts.English ?? FindReady(layouts.English),
      out var chosen)
      ? settings with { Layouts = chosen }
      : settings;

  private static LayoutId? FindReady(WorkingLayout layout) =>
    layout.Status == WorkingLayoutStatus.Ready ? layout.Layout?.Id : null;

  /// <summary>The focus thread must not wait for the file.</summary>
  private void OnLayoutsChanged() => Task.Run(
    () => ChangeSettings(settings => State is { } state ? ChooseLayouts(settings, state.Layouts) : settings));

  /// <summary>During the end a request is dropped: no window may open any more.</summary>
  private void OnSettingsRequested()
  {
    if (!_isStopRequested)
    {
      _notifier.RequestSettings();
    }
  }

  private void OnPuntoSwitcherChanged(bool isRunning)
  {
    if (isRunning)
    {
      _log?.OnPuntoSwitcherFound();
    }

    _notifier.SetProblem(ProgramProblem.PuntoSwitcherRunning, isRunning);
  }

  private void StartThreads(ProgramThreads threads, ProgramLog log)
  {
    try
    {
      threads.Start();
      log.OnHookInstalled(GetTimeSinceProcessStart());
    }
    catch (Win32Exception exception)
    {
      log.OnProblem(InputProblem.HookNotInstalled, exception.GetType());
      _notifier.SetProblem(ProgramProblem.HookNotInstalled, exists: true);
    }
  }

  private static TimeSpan GetTimeSinceProcessStart()
  {
    using var self = Process.GetCurrentProcess();
    return DateTime.UtcNow - self.StartTime.ToUniversalTime();
  }

  /// <param name="settings">The settings.</param>
  /// <param name="log">Gets an error.</param>
  /// <param name="isQuiet">Whether the user gets no message about an error.</param>
  private SettingsSaveError? Save(AppSettings settings, ProgramLog log, bool isQuiet = false)
  {
    var error = _store.Save(settings);
    if (error is { } reason)
    {
      log.OnSettingsNotSaved(reason);
    }

    if (error is null || !isQuiet)
    {
      _notifier.SetProblem(ProgramProblem.SettingsNotSaved, exists: error is not null);
    }

    return error;
  }

  private void Stop()
  {
    _punto?.Dispose();
    if (_threads is { } threads)
    {
      // On a thread of its own, because this one can be the UI thread or the one with an error, and because only so all
      // parts have one limit together. What hangs then ends with the process.
      var time = TimeSpan.Zero;
      var stopper = new Thread(() => time = StopThreads(threads)) { Name = "Stop", IsBackground = true };
      stopper.Start();

      // Each thread has a longer limit and is then left alone. On a busy computer that can come before this wait ends,
      // but the time still tells it.
      if (!stopper.Join(ThreadsTime) || time >= ThreadsTime)
      {
        _log?.OnStopIncomplete();
      }
    }

    _notifier.Dispose();
    _statistics.Dispose();
    _log?.OnStopped();
    _telemetry?.Dispose();
    _files?.Dispose();
    _loggers?.Dispose();
    _errors?.Dispose();
    _instance?.Dispose();
  }

  private TimeSpan StopThreads(ProgramThreads threads)
  {
    var start = Stopwatch.GetTimestamp();
    try
    {
      threads.Stop();
    }
    catch (Exception exception)
    {
      _log?.OnUnhandledError(ErrorOrigin.Thread, exception);
    }

    return Stopwatch.GetElapsedTime(start);
  }
}
