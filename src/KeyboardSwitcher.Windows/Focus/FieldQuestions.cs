namespace KeyboardSwitcher.Windows.Focus;

/// <summary>
/// Answers questions about the focused field on threads of its own, because a program can take long to answer.
/// </summary>
/// <remarks>
/// Only the newest question waits, so there is no queue. If the program of an older question still blocks its thread, the
/// new question gets another thread, up to a small limit.
/// </remarks>
/// <param name="createReader">Creates the reader of a thread, on this thread.</param>
/// <param name="onAnswer">Gets the number of the question and the answer, on any thread.</param>
/// <param name="onReaderFailed">Gets the type of the error if a reader cannot be created. It is reported once.</param>
internal sealed class FieldQuestions(
  Func<IFieldReader> createReader, Action<long, FieldAnswer> onAnswer, Action<Type> onReaderFailed)
  : IFieldQuestions, IDisposable
{
  internal const int MaximumThreads = 4;

  private readonly object _lock = new();
  private (long Question, nint Window)? _waiting;
  private int _threads;
  private int _idleThreads;
  private bool _isFailureReported;
  private bool _isClosed;

  public void Ask(long question, nint window)
  {
    lock (_lock)
    {
      if (_isClosed)
      {
        return;
      }

      _waiting = (question, window);
      if (_idleThreads > 0)
      {
        Monitor.Pulse(_lock);
      }
      else if (_threads < MaximumThreads)
      {
        // UI Automation needs a thread without windows in the multithreaded apartment. The end of the program must not
        // wait for a program that hangs.
        var thread = new Thread(Run) { Name = "Focus questions", IsBackground = true };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
        _threads++;
      }
    }
  }

  /// <summary>Ends the threads without waiting for them. A late answer can still come.</summary>
  public void Dispose()
  {
    lock (_lock)
    {
      _isClosed = true;
      _waiting = null;
      Monitor.PulseAll(_lock);
    }
  }

  private void Run()
  {
    IFieldReader? reader = null;
    while (Take() is { } next)
    {
      onAnswer(next.Question, Read(ref reader, next.Window));
    }

    reader?.Dispose();
  }

  private (long Question, nint Window)? Take()
  {
    lock (_lock)
    {
      while (_waiting is null && !_isClosed)
      {
        _idleThreads++;
        Monitor.Wait(_lock);
        _idleThreads--;
      }

      var next = _waiting;
      _waiting = null;
      return next;
    }
  }

  private FieldAnswer Read(ref IFieldReader? reader, nint window)
  {
    try
    {
      reader ??= createReader();
      return reader.Read(window);
    }
    catch (Exception exception)
    {
      if (reader is null)
      {
        ReportFailure(exception.GetType());
      }

      return new(FieldAnswerKind.Nothing);
    }
  }

  private void ReportFailure(Type exceptionType)
  {
    lock (_lock)
    {
      if (_isFailureReported)
      {
        return;
      }

      _isFailureReported = true;
    }

    onReaderFailed(exceptionType);
  }
}
