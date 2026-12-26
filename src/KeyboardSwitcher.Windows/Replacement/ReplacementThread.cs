using System.Collections.Concurrent;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Layouts;

namespace KeyboardSwitcher.Windows.Replacement;

/// <summary>
/// The thread that replaces text, changes the layout and replays held keys. It has the parts of
/// <see cref="ICorrectionCommands"/> that send input; the owner of the engine connects them.
/// </summary>
/// <remarks>
/// <code>
/// engine --Replace, Replay--> queue --> this thread --> SendInput, layout
///    ^                                      |
///    +-------- InputThread.Post ------------+
///
/// engine --Release--> SendInput on the thread of the engine
/// </code>
/// The selected text is not here: the clipboard needs a thread of another kind, see the architecture. That thread can use
/// the same <see cref="KeySender"/> and <see cref="LayoutSwitcher"/>.
/// </remarks>
public sealed class ReplacementThread : IDisposable
{
  // Longer than one request can take, and the engine has never more than one.
  private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(2);

  private readonly IReplacementSystem _system;
  private readonly IReplacementEvents _events;
  private readonly TimeProvider _time;
  private readonly Replacer _replacer;
  private readonly KeySender _sender;
  private readonly BlockingCollection<(InputRequest Request, long RequestedAt)> _queue = [];
  private readonly Lock _lock = new();

  private Thread? _thread;
  private Func<Action<CorrectionEngine>, bool>? _post;

  /// <summary>Creates the thread. Requests wait until <see cref="Start(InputThread)"/>.</summary>
  /// <param name="layouts">The installed layouts.</param>
  /// <param name="getFocus">Returns the current focus, see <see cref="Focus.FocusThread.Current"/>.</param>
  /// <param name="events">Gets the problems.</param>
  /// <param name="time">The clock of the engine.</param>
  public ReplacementThread(
    LayoutReader layouts, Func<FocusSnapshot> getFocus, IReplacementEvents events, TimeProvider time)
    : this(layouts, getFocus, events, time, new ReplacementSystem())
  {
  }

  internal ReplacementThread(
    LayoutReader layouts,
    Func<FocusSnapshot> getFocus,
    IReplacementEvents events,
    TimeProvider time,
    IReplacementSystem system)
  {
    ArgumentNullException.ThrowIfNull(layouts);
    ArgumentNullException.ThrowIfNull(getFocus);
    ArgumentNullException.ThrowIfNull(events);
    ArgumentNullException.ThrowIfNull(time);

    _system = system;
    _events = events;
    _time = time;
    _sender = new(system);
    _replacer = new(system, layouts, getFocus, Report, time);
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
      ObjectDisposedException.ThrowIf(_queue.IsAddingCompleted, this);
      if (_thread is not null)
      {
        throw new InvalidOperationException("The replacement thread was started already.");
      }

      _post = post;
      _thread = new Thread(Run)
      {
        Name = "Replacement",

        // A program that ends without Dispose must not stay alive.
        IsBackground = true,

        // The keys of the user wait for it.
        Priority = ThreadPriority.AboveNormal,
      };
      _thread.Start();
    }
  }

  /// <summary>See <see cref="ICorrectionCommands.Replace"/>.</summary>
  public void Replace(ReplacementRequest request)
  {
    ArgumentNullException.ThrowIfNull(request);

    if (!TryAdd(request))
    {
      // The engine continues at once and does not wait for the time limit.
      Complete(request, InputOutcome.Failed);
    }
  }

  /// <summary>See <see cref="ICorrectionCommands.Replay"/>.</summary>
  public void Replay(ReplayRequest request)
  {
    ArgumentNullException.ThrowIfNull(request);

    if (!TryAdd(request) && request.TryBegin())
    {
      Release(request.Keys);
      Complete(request, InputOutcome.Completed);
    }
  }

  /// <summary>
  /// See <see cref="ICorrectionCommands.Release"/>. It does not need the thread, so it works also before the start and
  /// after the end, when the input thread gives its last keys back.
  /// </summary>
  public void Release(ReadOnlyMemory<KeyEvent> keys)
  {
    try
    {
      if (!_sender.SendUserKeys(keys.Span))
      {
        Report(ReplacementProblem.KeysLost, null);
      }
    }
    catch (Exception exception)
    {
      // The engine would send the keys again after an error, and some of them may be typed already.
      Report(ReplacementProblem.WorkerFailed, exception);
    }
  }

  /// <summary>
  /// Finishes the work and ends the thread. It waits for the thread, but not for ever, so that a program can always end.
  /// Dispose the input thread first: it still sends keys at its end.
  /// </summary>
  public void Dispose()
  {
    Thread? thread;
    lock (_lock)
    {
      _queue.CompleteAdding();
      thread = _thread;
    }

    if (thread is null)
    {
      _system.Dispose();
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
      foreach (var (request, requestedAt) in _queue.GetConsumingEnumerable())
      {
        Complete(request, request switch
        {
          ReplacementRequest replacement => _replacer.Replace(replacement, requestedAt),
          ReplayRequest replay => _replacer.Replay(replay),
          _ => InputOutcome.Failed,
        });
      }
    }
    finally
    {
      _system.Dispose();
    }
  }

  /// <returns>False after the end.</returns>
  private bool TryAdd(InputRequest request)
  {
    // The lock is held only for moments, never while input is sent.
    lock (_lock)
    {
      return !_queue.IsAddingCompleted && _queue.TryAdd((request, _time.GetTimestamp()));
    }
  }

  private void Complete(InputRequest request, InputOutcome outcome)
  {
    try
    {
      // If the input thread has ended, nobody waits.
      _post?.Invoke(engine => engine.Complete(request, outcome));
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
