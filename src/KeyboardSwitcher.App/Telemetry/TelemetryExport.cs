using KeyboardSwitcher.App.Logging;
using KeyboardSwitcher.Core.Settings;
using Microsoft.Extensions.Logging;

namespace KeyboardSwitcher.App.Telemetry;

/// <summary>
/// Turns the export of the telemetry on and off while the program runs (TEL-1). It is also a provider for the logging of
/// .NET beside <see cref="LogFiles"/>, so that the log entries are exported too (TEL-5).
/// </summary>
/// <remarks>
/// <code>
/// metrics, traces ----\
///                      +--> session: bounded queues --> threads of the SDK --> receiver on this computer
/// log entries --------/     (exists only while telemetry is on)
/// </code>
/// The exported log does not depend on the settings of the log file. It has the entries of the level Info and above.
/// </remarks>
public sealed class TelemetryExport : ILoggerProvider
{
  /// <summary>
  /// The time for the last export. A receiver that does not answer must not keep the program alive. It is the limit for
  /// everything together.
  /// </summary>
  internal static readonly TimeSpan ShutdownTime = TimeSpan.FromSeconds(1);

  private readonly Lock _lock = new();
  private readonly TimeSpan _shutdownTime;
  private readonly Func<TelemetryAddress, ITelemetryExporters> _createExporters;
  private volatile TelemetrySettings _settings;
  private volatile TelemetrySession? _session;
  private TelemetryAddress? _address;
  private bool _isWarm;
  private Task _work;
  private long _closesAt = long.MaxValue;

  /// <summary>Starts the export if it is on. It returns when traces and metrics are collected.</summary>
  public TelemetryExport(TelemetrySettings settings)
    : this(settings, address => new OtlpExporters(address), ShutdownTime)
  {
  }

  internal TelemetryExport(
    TelemetrySettings settings, Func<TelemetryAddress, ITelemetryExporters> createExporters, TimeSpan shutdownTime)
  {
    ArgumentNullException.ThrowIfNull(settings);

    _settings = settings;
    _createExporters = createExporters;
    _shutdownTime = shutdownTime;
    _work = settings.IsOn ? Task.Run(Apply) : Task.CompletedTask;

    // It does not throw: the program works without telemetry too. The error is reported as one of a task.
    Task.WaitAny(_work);
  }

  /// <summary>The settings that apply now.</summary>
  public TelemetrySettings Settings => _settings;

  /// <summary>Whether the last changes of the settings are done.</summary>
  internal Task Work
  {
    get
    {
      lock (_lock)
      {
        return _work;
      }
    }
  }

  /// <summary>
  /// Replaces the settings without a restart (FR-84). It returns at once: the end of the old export can take a second and
  /// goes on in the background.
  /// </summary>
  public void ChangeSettings(TelemetrySettings settings)
  {
    ArgumentNullException.ThrowIfNull(settings);

    lock (_lock)
    {
      if (_closesAt == long.MaxValue)
      {
        Enqueue(settings);
      }
    }
  }

  /// <inheritdoc />
  public ILogger CreateLogger(string categoryName) => new Logger(this);

  /// <summary>
  /// Exports the rest and ends the export. It returns after <see cref="ShutdownTime"/> at the latest. What is not
  /// finished then ends in the background and sends nothing more.
  /// </summary>
  public void Dispose()
  {
    Task work;
    lock (_lock)
    {
      if (_closesAt == long.MaxValue)
      {
        Volatile.Write(ref _closesAt, ExportDeadline.After(_shutdownTime));

        // The work can start late or wait for the end of an older session.
        _session?.StopSendingAt(_closesAt);
        Enqueue(_settings with { IsOn = false });
      }

      work = _work;
    }

    Task.WaitAny([work], ExportDeadline.GetRemainingMilliseconds(_closesAt));
  }

  private void Enqueue(TelemetrySettings settings)
  {
    _settings = settings;
    if (_work.IsCompleted && !settings.IsOn && _session is null)
    {
      return;
    }

    _work = _work.ContinueWith(
      _ => Apply(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
  }

  /// <summary>Brings the session in line with the last settings. The calls run one after another.</summary>
  private void Apply()
  {
    var settings = _settings;
    var address = settings.IsOn ? settings.Address : null;
    if (address == _address)
    {
      return;
    }

    var old = _session;
    _session = null;
    _address = null;
    old?.End(Math.Min(ExportDeadline.After(_shutdownTime), Volatile.Read(ref _closesAt)));
    if (address is not null)
    {
      if (!_isWarm)
      {
        _isWarm = true;
        TelemetryWarmUp.Run();
      }

      _session = new TelemetrySession(_createExporters(address));
      _address = address;
    }
  }

  private sealed class Logger(TelemetryExport export) : ILogger
  {
    public IDisposable? BeginScope<TState>(TState state)
      where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) =>
      logLevel is >= LogLevel.Information and not LogLevel.None && export._session is not null;

    public void Log<TState>(
      LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
      if (IsEnabled(logLevel) && export._session is { } session)
      {
        // The SDK would export the message of an exception, which can contain typed text (SEC-3).
        session.Logger.Log(
          logLevel,
          eventId,
          state,
          exception: null,
          exception is null ? formatter : (value, _) => $"{formatter(value, null)}: {ErrorDetails.Of(exception)}");
      }
    }
  }
}
