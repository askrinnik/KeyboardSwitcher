using System.Collections.Concurrent;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Replacement;

namespace KeyboardSwitcher.Windows.Selection;

/// <summary>
/// The thread that converts the selected text over the clipboard. It has the part
/// <see cref="ICorrectionCommands.ConvertSelection"/>; the owner of the engine connects it.
/// </summary>
/// <remarks>
/// <code>
/// engine --ConvertSelection--> queue --> this thread --> Ctrl+C, clipboard, Ctrl+V, layout
///    ^                                      |
///    +-------- InputThread.Post ------------+
/// </code>
/// It is not the replacement thread, because it handles messages: the owner of the clipboard has to answer other
/// programs at any time. It also watches the clipboard after the answer to the engine if a program is slow, and the held
/// keys must not wait for that.
/// </remarks>
public sealed class SelectionThread : IDisposable
{
  private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(2);

  private readonly IReplacementSystem _system;
  private readonly IClipboardSystem _clipboard;
  private readonly IReplacementEvents _events;
  private readonly TimeProvider _time;
  private readonly SelectionConverter _converter;
  private readonly ConcurrentQueue<(SelectionRequest Request, long RequestedAt)> _queue = [];
  private readonly AutoResetEvent _wake = new(initialState: false);
  private readonly Lock _lock = new();

  private Thread? _thread;
  private Func<Action<CorrectionEngine>, bool>? _post;
  private bool _isStopRequested;

  /// <summary>Creates the thread. Requests wait until <see cref="Start(InputThread)"/>.</summary>
  /// <param name="layouts">The installed layouts.</param>
  /// <param name="getFocus">Returns the current focus, see <see cref="Focus.FocusThread.Current"/>.</param>
  /// <param name="events">Gets the problems.</param>
  /// <param name="time">The clock of the engine.</param>
  public SelectionThread(
    LayoutReader layouts, Func<FocusSnapshot> getFocus, IReplacementEvents events, TimeProvider time)
    : this(layouts, getFocus, events, time, new ReplacementSystem(), new ClipboardSystem())
  {
  }

  internal SelectionThread(
    LayoutReader layouts,
    Func<FocusSnapshot> getFocus,
    IReplacementEvents events,
    TimeProvider time,
    IReplacementSystem system,
    IClipboardSystem clipboard)
  {
    ArgumentNullException.ThrowIfNull(layouts);
    ArgumentNullException.ThrowIfNull(getFocus);
    ArgumentNullException.ThrowIfNull(events);
    ArgumentNullException.ThrowIfNull(time);

    _system = system;
    _clipboard = clipboard;
    _events = events;
    _time = time;
    _converter = new(system, clipboard, layouts, getFocus, Report, time);
  }

  /// <summary>Starts the thread.</summary>
  /// <param name="input">The thread of the engine. It gets the results.</param>
  public void Start(InputThread input)
  {
    ArgumentNullException.ThrowIfNull(input);

    Start(input.Post);
  }

  internal void Start(Func<Action<CorrectionEngine>, bool> post)
  {
    lock (_lock)
    {
      ObjectDisposedException.ThrowIf(_isStopRequested, this);
      if (_thread is not null)
      {
        throw new InvalidOperationException("The selection thread was started already.");
      }

      _post = post;

      // A program that ends without Dispose must not stay alive.
      _thread = new Thread(Run) { Name = "Clipboard", IsBackground = true };

      // The kind of thread that Windows expects for the clipboard.
      _thread.SetApartmentState(ApartmentState.STA);
      _thread.Start();
    }
  }

  /// <summary>See <see cref="ICorrectionCommands.ConvertSelection"/>.</summary>
  public void ConvertSelection(SelectionRequest request)
  {
    ArgumentNullException.ThrowIfNull(request);

    bool isAdded;
    lock (_lock)
    {
      isAdded = !_isStopRequested;
      if (isAdded)
      {
        _queue.Enqueue((request, _time.GetTimestamp()));
        _wake.Set();
      }
    }

    if (!isAdded)
    {
      // The engine continues at once and does not wait for the time limit.
      Complete(request, InputOutcome.Failed, null);
    }
  }

  /// <summary>
  /// Finishes the work, restores the clipboard and ends the thread. It waits for the thread, but not for ever, so that a
  /// program can always end.
  /// </summary>
  public void Dispose()
  {
    Thread? thread;
    lock (_lock)
    {
      if (_isStopRequested)
      {
        return;
      }

      _isStopRequested = true;
      _converter.Stop();
      _wake.Set();
      thread = _thread;
    }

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
      try
      {
        _clipboard.Start();
      }
      catch (Exception exception)
      {
        // Every request then ends without a change, because the clipboard cannot be opened.
        Report(ReplacementProblem.ClipboardUnavailable, exception);
      }

      while (true)
      {
        while (_queue.TryDequeue(out var item))
        {
          _converter.Convert(
            item.Request, item.RequestedAt, (outcome, layout) => Complete(item.Request, outcome, layout));
        }

        lock (_lock)
        {
          if (_isStopRequested && _queue.IsEmpty)
          {
            return;
          }
        }

        var handle = _wake.SafeWaitHandle.DangerousGetHandle();
        _ = User32.MsgWaitForMultipleObjectsEx(
          1, handle, Kernel32.Infinite, User32.AllInput, User32.WakeForWaitingInput);
        _clipboard.HandleMessages();
      }
    }
    finally
    {
      Close();
    }
  }

  private void Close()
  {
    _clipboard.Dispose();
    _system.Dispose();
    _wake.Dispose();
  }

  private void Complete(SelectionRequest request, InputOutcome outcome, Language? layout)
  {
    try
    {
      // If the input thread has ended, nobody waits.
      _post?.Invoke(engine => engine.Complete(request, outcome, layout));
    }
    catch (Exception exception)
    {
      Report(ReplacementProblem.WorkerFailed, exception);
    }
  }

  private void Report(ReplacementProblem problem, Exception? exception)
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
}
