using System.Runtime.CompilerServices;

namespace KeyboardSwitcher.App.Logging;

/// <summary>
/// Logs the errors that no code handled: of the user interface, of tasks and of all threads. After an error of a thread
/// it also ends the process, because .NET would write the message of the error, which can contain typed text, to the
/// event log of Windows and to an error report (SEC-3).
/// </summary>
public sealed class UnhandledErrors : IDisposable
{
  private static readonly TimeSpan FlushTimeout = TimeSpan.FromSeconds(1);

  private readonly ProgramLog _log;
  private readonly LogFiles _files;
  private readonly Action _release;
  private readonly Action _endProcess;

  // An error of the user interface comes a second time as an error of its thread.
  private volatile Exception? _lastOfInterface;

  /// <summary>Starts to listen.</summary>
  /// <param name="log">The log.</param>
  /// <param name="files">The files of the log. They are completed before the process ends.</param>
  /// <param name="release">
  /// Gives the keyboard and the clipboard back. It has to have a limit, because the thread with the error can hold a lock.
  /// </param>
  /// <param name="endProcess">Ends the process at once.</param>
  public UnhandledErrors(ProgramLog log, LogFiles files, Action release, Action endProcess)
  {
    _log = log;
    _files = files;
    _release = release;
    _endProcess = endProcess;
    TaskScheduler.UnobservedTaskException += OnTaskError;
    AppDomain.CurrentDomain.UnhandledException += OnThreadError;
  }

  /// <summary>Stops listening.</summary>
  public void Dispose()
  {
    TaskScheduler.UnobservedTaskException -= OnTaskError;
    AppDomain.CurrentDomain.UnhandledException -= OnThreadError;
  }

  /// <summary>Logs an error of the user interface. The dispatcher of WPF reports it before the process ends.</summary>
  public void OnInterfaceError(Exception exception)
  {
    _lastOfInterface = exception;
    _log.OnUnhandledError(ErrorOrigin.UserInterface, exception);
  }

  internal void OnTaskError(object? sender, UnobservedTaskExceptionEventArgs e) =>
    _log.OnUnhandledError(ErrorOrigin.Task, e.Exception);

  internal void OnThreadError(object sender, UnhandledExceptionEventArgs e)
  {
    try
    {
      // Other languages can throw objects that are not exceptions.
      var exception = e.ExceptionObject as Exception ?? new RuntimeWrappedException(e.ExceptionObject);
      if (!ReferenceEquals(exception, _lastOfInterface))
      {
        _log.OnUnhandledError(ErrorOrigin.Thread, exception);
      }

      // If the release hangs or fails, the reason of the end is on the disk already.
      _files.Flush(FlushTimeout);
      _release();
    }
    finally
    {
      _endProcess();
    }
  }
}
