using System.Collections.Concurrent;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Focus;

/// <summary>
/// Follows the focused window, its field and its layout on a thread of its own. It waits for no other program: questions
/// that can take long are answered on other threads.
/// </summary>
/// <remarks>
/// <code>
/// events of Windows ----------------\
/// Expect..., Ask..., ChangeSettings -+--> FocusTracker --> IFocusEvents
/// regular check --------------------/        |     ^
///                                            v     |
///                                       FieldQuestions (field, cursor) --> UI Automation
/// </code>
/// </remarks>
public sealed class FocusThread : IDisposable
{
  private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(2);

  private readonly IFocusSystem _system;
  private readonly IFocusEvents _events;
  private readonly FocusTracker _tracker;
  private readonly FieldQuestions _questions;
  private readonly FieldQuestions _cursorQuestions;

  // Bounded: there is at most one entry for each thread that answers questions, and one for each failed reader.
  private readonly ConcurrentQueue<Action> _work = new();
  private readonly AutoResetEvent _wake = new(initialState: false);
  private readonly Lock _lock = new();

  private Thread? _thread;
  private LayoutSettings? _newSettings;
  private int _isChangeExpected;
  private int _isLayoutChangeExpected;
  private long _cursorQuestion;
  private volatile bool _isStopRequested;
  private bool _isWakeClosed;

  /// <summary>Creates the thread. Nothing happens before <see cref="Start"/>.</summary>
  /// <param name="layouts">The layouts. This thread refreshes them.</param>
  /// <param name="settings">The choice of the layouts.</param>
  /// <param name="events">Gets what was found out.</param>
  /// <param name="time">The clock of the engine and of <paramref name="layouts"/>.</param>
  public FocusThread(LayoutReader layouts, LayoutSettings settings, IFocusEvents events, TimeProvider time)
    : this(
      layouts,
      settings,
      events,
      time,
      new FocusSystem(),
      static () => new AutomationFieldReader(),
      static () => new AutomationFieldReader(isCursorNeeded: true))
  {
  }

  internal FocusThread(
    LayoutReader layouts,
    LayoutSettings settings,
    IFocusEvents events,
    TimeProvider time,
    IFocusSystem system,
    Func<IFieldReader> createReader,
    Func<IFieldReader> createCursorReader)
  {
    ArgumentNullException.ThrowIfNull(layouts);
    ArgumentNullException.ThrowIfNull(settings);
    ArgumentNullException.ThrowIfNull(events);
    ArgumentNullException.ThrowIfNull(time);

    _system = system;
    _events = events;
    _questions = new(
      createReader,
      (question, answer) => Post(() => _tracker!.Receive(question, answer)),
      exceptionType => Post(() => events.OnProblem(FocusProblem.AutomationUnavailable, exceptionType)));

    // Threads of its own: a waiting question about the cursor must not replace one about a password (SEC-4). Without a
    // reader there is no answer, and the first instance reports the reason.
    _cursorQuestions = new(
      createCursorReader, (question, answer) => Post(() => _tracker!.ReceiveCursor(question, answer)), static _ => { });
    _tracker = new(system, _questions, _cursorQuestions, layouts, settings, events, time);
  }

  /// <summary>The last reported focus. It can be read on every thread (NFR-3).</summary>
  public FocusSnapshot Current => _tracker.Current;

  /// <summary>Starts the thread. It does not wait for the first result.</summary>
  public void Start()
  {
    lock (_lock)
    {
      ObjectDisposedException.ThrowIf(_isStopRequested, this);
      if (_thread is not null)
      {
        throw new InvalidOperationException("The focus thread was started already.");
      }

      // A program that ends without Dispose must not stay alive.
      _thread = new Thread(Run) { Name = "Focus", IsBackground = true };
      _thread.Start();
    }
  }

  /// <summary>
  /// Tells that a key or a click has just reached the program that often moves the focus: Tab, Enter or a mouse button.
  /// In a program that draws its fields the field then counts as unknown until it is read again (SEC-4). It never waits,
  /// so the keyboard hook can call it.
  /// </summary>
  public void ExpectChange()
  {
    Volatile.Write(ref _isChangeExpected, 1);
    Wake();
  }

  /// <summary>
  /// Tells that Windows has just got a key that can switch the layout. The layout is then read at once and often for a
  /// moment, because the next letters belong to the new one. It never waits, so the keyboard hook can call it.
  /// </summary>
  public void ExpectLayoutChange()
  {
    Volatile.Write(ref _isLayoutChangeExpected, 1);
    Wake();
  }

  /// <summary>
  /// Asks what stands before the cursor. The program first gets a moment for the key that has just reached it, and a newer
  /// question replaces this one. It never waits, so the keyboard hook can call it.
  /// </summary>
  /// <param name="question">A number above zero that comes back with the answer.</param>
  public void AskAboutCursor(long question)
  {
    Volatile.Write(ref _cursorQuestion, question);
    Wake();
  }

  /// <summary>The user chose other layouts.</summary>
  public void ChangeSettings(LayoutSettings settings)
  {
    ArgumentNullException.ThrowIfNull(settings);

    Volatile.Write(ref _newSettings, settings);
    Wake();
  }

  /// <summary>
  /// Ends the thread. It waits for the thread, but not for ever and not for a program that hangs, so that this program
  /// can always end.
  /// </summary>
  public void Dispose()
  {
    Thread? thread;
    lock (_lock)
    {
      _isStopRequested = true;
      thread = _thread;
    }

    Wake();
    if (thread is null)
    {
      Close();
    }
    else if (thread != Thread.CurrentThread)
    {
      thread.Join(StopTimeout);
    }
  }

  private void Run()
  {
    try
    {
      Do(() =>
      {
        if (!_system.StartEvents((window, isWindowItself) => Do(() => _tracker.HandleEvent(window, isWindowItself))))
        {
          Report(FocusProblem.EventsUnavailable);
        }
      });

      while (!_isStopRequested)
      {
        Do(_tracker.RunDue);
        Wait();
        RunMessages();
        RunWork();
      }
    }
    finally
    {
      _system.StopEvents();
      Close();
    }
  }

  private void Wait()
  {
    var handle = _wake.SafeWaitHandle.DangerousGetHandle();
    var milliseconds = (uint)Math.Ceiling(_tracker.TimeToNextCheck.TotalMilliseconds);
    _ = User32.MsgWaitForMultipleObjectsEx(1, handle, milliseconds, User32.AllInput, User32.WakeForWaitingInput);
  }

  /// <summary>Windows calls the handler of the events inside of this.</summary>
  private static void RunMessages()
  {
    while (User32.PeekMessage(out var message, 0, 0, 0, User32.RemoveMessage))
    {
      User32.DispatchMessage(message);
    }
  }

  private void RunWork()
  {
    if (Interlocked.Exchange(ref _newSettings, null) is { } settings)
    {
      Do(() => _tracker.ChangeSettings(settings));
    }

    while (_work.TryDequeue(out var work))
    {
      Do(work);
    }

    // After the answers: one that was given before the key must not count for the field after it.
    if (Interlocked.Exchange(ref _isChangeExpected, 0) != 0)
    {
      Do(_tracker.ExpectChange);
    }

    if (Interlocked.Exchange(ref _isLayoutChangeExpected, 0) != 0)
    {
      Do(_tracker.ExpectLayoutChange);
    }

    if (Interlocked.Exchange(ref _cursorQuestion, 0) is not 0 and var question)
    {
      Do(() => _tracker.AskAboutCursor(question));
    }
  }

  /// <summary>Does work in a way that an error, for example in a receiver of the events, does not end the thread.</summary>
  private void Do(Action work)
  {
    try
    {
      work();
    }
    catch (Exception exception)
    {
      Report(FocusProblem.CheckFailed, exception);
      try
      {
        _tracker.Forget();
      }
      catch (Exception)
      {
        // The receiver fails again. The next check starts from the beginning in any case.
      }
    }
  }

  private void Report(FocusProblem problem, Exception? exception = null)
  {
    try
    {
      _events.OnProblem(problem, exception?.GetType());
    }
    catch (Exception)
    {
      // The report itself failed, and there is no other place for it.
    }
  }

  private void Post(Action work)
  {
    _work.Enqueue(work);
    Wake();
  }

  private void Wake()
  {
    // The threads for the questions can be later than the end.
    lock (_lock)
    {
      if (!_isWakeClosed)
      {
        _wake.Set();
      }
    }
  }

  private void Close()
  {
    _questions.Dispose();
    _cursorQuestions.Dispose();
    lock (_lock)
    {
      _isWakeClosed = true;
      _wake.Dispose();
    }
  }
}
