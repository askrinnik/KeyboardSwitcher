namespace KeyboardSwitcher.Core.Correction;

/// <summary>
/// Work for another thread that changes the text. While it runs, the engine holds the keys of the user.
/// </summary>
/// <remarks>
/// The engine gives a request up when it is late or the focus moves. Only one side can win:
/// <code>
/// worker: TryBegin() is first   the input is sent, and the engine counts it as typed
/// engine: TryCancel() is first  TryBegin() is false, and nothing is ever sent
/// </code>
/// So a late worker can neither type the text twice nor lose the boundary key.
/// </remarks>
public abstract class InputRequest
{
  private const int Waiting = 0;
  private const int Begun = 1;
  private const int Cancelled = 2;

  private int _state;
  private volatile bool _isAbandoned;
  private volatile CorrectionStep[] _steps = [];

  private protected InputRequest()
  {
  }

  /// <summary>
  /// True if the engine no longer waits. A worker that has begun then ends without further steps, but it still types the
  /// new text if the old one is deleted already.
  /// </summary>
  public bool IsAbandoned => _isAbandoned;

  /// <summary>The parts that the worker has finished.</summary>
  internal IReadOnlyList<CorrectionStep> Steps => _steps;

  /// <summary>
  /// The worker reports a finished part before it gives the outcome. Only the worker calls it, but the engine can read
  /// the parts at any time, because it does not wait for a late worker.
  /// </summary>
  public void AddStep(CorrectionStep step) => _steps = [.. _steps, step];

  /// <summary>
  /// The worker calls it once, directly before the first input that changes the text and after all checks. If it is
  /// false, the worker sends nothing.
  /// </summary>
  public bool TryBegin() => Interlocked.CompareExchange(ref _state, Begun, Waiting) == Waiting;

  /// <summary>Hides the content: typed text must not reach a log (SEC-2).</summary>
  public sealed override string ToString() => GetType().Name;

  /// <summary>Gives the request up if the worker has not begun.</summary>
  /// <returns>True if nothing was sent and nothing will be.</returns>
  internal bool TryCancel()
  {
    var isCancelled = Interlocked.CompareExchange(ref _state, Cancelled, Waiting) != Begun;
    _isAbandoned |= isCancelled;
    return isCancelled;
  }

  /// <summary>Gives the request up in any case.</summary>
  /// <returns>Like <see cref="TryCancel"/>.</returns>
  internal bool Abandon()
  {
    _isAbandoned = true;
    return TryCancel();
  }
}
