using System.Runtime.CompilerServices;
using System.Windows.Threading;

namespace KeyboardSwitcher.App.Logging;

/// <summary>
/// Logs the errors that no code handled: of the user interface, of tasks and of all threads. It does not handle them, so
/// the process still ends where .NET wants it, and Windows removes the keyboard hook (NFR-6).
/// </summary>
public sealed class UnhandledErrors : IDisposable
{
  // The hook still exists while the process ends, so a longer wait would hold the keyboard.
  private static readonly TimeSpan FlushTimeout = TimeSpan.FromSeconds(1);

  private readonly ProgramLog _log;
  private readonly LogFiles _files;
  private readonly Dispatcher _dispatcher;

  // An error of the user interface comes a second time as an error of its thread.
  private volatile Exception? _lastOfInterface;

  /// <summary>Starts to listen.</summary>
  /// <param name="log">The log.</param>
  /// <param name="files">The files of the log. They are completed before the process ends.</param>
  /// <param name="dispatcher">The dispatcher of the user interface.</param>
  public UnhandledErrors(ProgramLog log, LogFiles files, Dispatcher dispatcher)
  {
    ArgumentNullException.ThrowIfNull(dispatcher);

    _log = log;
    _files = files;
    _dispatcher = dispatcher;
    _dispatcher.UnhandledException += OnInterfaceError;
    TaskScheduler.UnobservedTaskException += OnTaskError;
    AppDomain.CurrentDomain.UnhandledException += OnThreadError;
  }

  public void Dispose()
  {
    _dispatcher.UnhandledException -= OnInterfaceError;
    TaskScheduler.UnobservedTaskException -= OnTaskError;
    AppDomain.CurrentDomain.UnhandledException -= OnThreadError;
  }

  internal void OnInterfaceError(object sender, DispatcherUnhandledExceptionEventArgs e)
  {
    _lastOfInterface = e.Exception;
    _log.OnUnhandledError(ErrorOrigin.UserInterface, e.Exception);
  }

  internal void OnTaskError(object? sender, UnobservedTaskExceptionEventArgs e) =>
    _log.OnUnhandledError(ErrorOrigin.Task, e.Exception);

  internal void OnThreadError(object sender, UnhandledExceptionEventArgs e)
  {
    // Other languages can throw objects that are not exceptions.
    var exception = e.ExceptionObject as Exception ?? new RuntimeWrappedException(e.ExceptionObject);
    if (!ReferenceEquals(exception, _lastOfInterface))
    {
      _log.OnUnhandledError(ErrorOrigin.Thread, exception);
    }

    // The process ends directly after this method.
    _files.Flush(FlushTimeout);
  }
}
