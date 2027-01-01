using System.IO;
using System.Threading.Channels;
using KeyboardSwitcher.Core.Settings;
using Microsoft.Extensions.Logging;

namespace KeyboardSwitcher.App.Logging;

/// <summary>
/// The log files in the folder <c>logs</c> (LOG-1 to LOG-4), as a provider for the logging of .NET.
/// </summary>
/// <remarks>
/// <code>
/// any thread --> bounded queue --> log thread --> logs\keyboardswitcher-2026-12-25.log
/// </code>
/// Logging never waits and never throws, so it is allowed on the input thread (NFR-2). An entry that finds the queue full
/// or cannot be written is lost. The number of lost entries is written as soon as writing works again. Without write
/// access the program works without a log.
/// </remarks>
public sealed class LogFiles : ILoggerProvider
{
  /// <summary>The folder of the log files, next to the program.</summary>
  public const string FolderName = "logs";

  /// <summary>Enough for a burst of problems. Normal work makes a few entries in a minute.</summary>
  internal const int DefaultCapacity = 1000;

  /// <summary>The limit of <see cref="Dispose"/>.</summary>
  internal static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(2);

  private readonly Channel<Item> _queue;
  private readonly ILogTarget _target;
  private readonly TimeProvider _time;
  private readonly Thread _thread;
  private volatile LogSettings _settings;
  private long _lost;

  /// <summary>Starts the log thread. It also deletes old files.</summary>
  /// <param name="programFolder">The program folder.</param>
  /// <param name="settings">The settings of the log.</param>
  /// <param name="time">The clock for the time of the entries and the names of the files.</param>
  public LogFiles(string programFolder, LogSettings settings, TimeProvider time)
    : this(new LogFolder(Path.Combine(programFolder, FolderName)), settings, time, DefaultCapacity)
  {
  }

  internal LogFiles(ILogTarget target, LogSettings settings, TimeProvider time, int capacity)
  {
    _target = target;
    _settings = settings;
    _time = time;

    // Without the synchronous continuation, a thread of the pool would have to wake the log thread. On a busy computer none
    // can be free before the limit of the end, and the last entries would be lost. It runs no code of the log thread.
    _queue = Channel.CreateBounded<Item>(
      new BoundedChannelOptions(capacity) { SingleReader = true, AllowSynchronousContinuations = true });
    _thread = new Thread(Run) { IsBackground = true, Name = "Log" };
    _thread.Start();
    Wake();
  }

  /// <summary>Replaces the settings. They apply at once and without a restart (FR-84).</summary>
  public void ChangeSettings(LogSettings settings)
  {
    ArgumentNullException.ThrowIfNull(settings);

    _settings = settings;
    Wake();
  }

  /// <inheritdoc />
  public ILogger CreateLogger(string categoryName) => new Logger(this);

  /// <summary>Waits until all entries before this call are written, for example before the process ends.</summary>
  /// <returns>False if the time was not enough.</returns>
  public bool Flush(TimeSpan timeout)
  {
    var start = _time.GetTimestamp();
    var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    if (!SpinWait.SpinUntil(() => _queue.Writer.TryWrite(new Item(Done: done)) || _queue.Reader.Completion.IsCompleted, timeout))
    {
      return false;
    }

    var rest = timeout - _time.GetElapsedTime(start);
    return Task.WaitAny([done.Task, _queue.Reader.Completion], rest > TimeSpan.Zero ? rest : TimeSpan.Zero) >= 0;
  }

  /// <summary>Writes the waiting entries and closes the file. Later entries are ignored.</summary>
  public void Dispose()
  {
    _queue.Writer.TryComplete();

    // A disk that does not answer must not keep the program alive.
    _thread.Join(CloseTimeout);
  }

  private bool IsEnabled(LogLevel level) => _settings is { IsOn: true } settings && level switch
  {
    LogLevel.Critical or LogLevel.Error => true,
    LogLevel.Warning => settings.Level >= LogSeverity.Warning,
    LogLevel.Information => settings.Level >= LogSeverity.Info,
    _ => false,
  };

  private void Add(LogLevel level, string text)
  {
    if (!_queue.Writer.TryWrite(new Item(_time.GetLocalNow(), level, text)))
    {
      Interlocked.Increment(ref _lost);
    }
  }

  // If the queue is full, the thread is awake and sees the new settings with the next entry.
  private void Wake() => _queue.Writer.TryWrite(default);

  private void Run()
  {
    var cleaned = (Day: default(DateOnly), Days: 0);
    while (_queue.Reader.WaitToReadAsync().AsTask().GetAwaiter().GetResult())
    {
      while (_queue.Reader.TryRead(out var item))
      {
        var settings = _settings;
        var today = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
        if (cleaned != (today, settings.DaysToKeep))
        {
          cleaned = (today, settings.DaysToKeep);
          _target.DeleteOld(today, settings);
        }

        if (item.Text is not null)
        {
          Write(item.Time, item.Level, item.Text, settings);
        }

        if (item.Done is not null)
        {
          ReportLost();
          item.Done.SetResult();
        }
      }

      ReportLost();
      if (!_settings.IsOn)
      {
        _target.Close();
      }
    }

    ReportLost();
    _target.Close();
  }

  private void Write(DateTimeOffset time, LogLevel level, string text, LogSettings settings)
  {
    // The gap is before this entry.
    ReportLost();
    if (!_target.TryWrite(time, level, text, settings))
    {
      Interlocked.Increment(ref _lost);
    }
  }

  private void ReportLost()
  {
    var settings = _settings;
    if (!settings.IsOn || Interlocked.Exchange(ref _lost, 0) is not (> 0 and var lost))
    {
      return;
    }

    if (!_target.TryWrite(_time.GetLocalNow(), LogLevel.Warning, $"Log entries lost: {lost}", settings))
    {
      Interlocked.Add(ref _lost, lost);
    }
  }

  /// <summary>One entry, a request to report that everything before is written, or only a signal to wake up.</summary>
  private readonly record struct Item(
    DateTimeOffset Time = default,
    LogLevel Level = default,
    string? Text = null,
    TaskCompletionSource? Done = null);

  private sealed class Logger(LogFiles files) : ILogger
  {
    public IDisposable? BeginScope<TState>(TState state)
      where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => files.IsEnabled(logLevel);

    public void Log<TState>(
      LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
      if (!IsEnabled(logLevel))
      {
        return;
      }

      // The program gives no exception to a logger. If other code does, its message must not reach the file (SEC-3).
      var text = formatter(state, null);
      files.Add(logLevel, exception is null ? text : $"{text}: {ErrorDetails.Of(exception)}");
    }
  }
}
