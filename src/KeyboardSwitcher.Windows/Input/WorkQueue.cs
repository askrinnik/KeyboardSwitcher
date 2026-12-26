using System.Collections.Concurrent;
using KeyboardSwitcher.Core.Correction;

namespace KeyboardSwitcher.Windows.Input;

/// <summary>Work of other threads for the engine. Adding never waits, and the order is kept.</summary>
/// <param name="wake">
/// Makes the input thread call <see cref="Run"/>. It is called from any thread and returns false if that is not possible
/// now.
/// </param>
internal sealed class WorkQueue(Func<bool> wake)
{
  private readonly ConcurrentQueue<Action<CorrectionEngine>> _work = new();
  private volatile bool _isClosed;
  private int _isWakeRequested;

  /// <returns>False if the queue is closed and the work will not be done.</returns>
  internal bool Add(Action<CorrectionEngine> work)
  {
    if (_isClosed)
    {
      return false;
    }

    _work.Enqueue(work);
    RequestWake();
    return true;
  }

  /// <summary>Does the work that is waiting now. Work that is added meanwhile has to wait for the keys.</summary>
  internal void Run(Action<Action<CorrectionEngine>> execute)
  {
    // Before the count: work that is added afterwards wakes the thread again.
    Interlocked.Exchange(ref _isWakeRequested, 0);
    for (var rest = _work.Count; rest > 0 && _work.TryDequeue(out var work); rest--)
    {
      execute(work);
    }

    if (!_work.IsEmpty)
    {
      RequestWake();
    }
  }

  internal void Close()
  {
    _isClosed = true;
    _work.Clear();
  }

  private void RequestWake()
  {
    if (Interlocked.Exchange(ref _isWakeRequested, 1) == 0 && !wake())
    {
      Interlocked.Exchange(ref _isWakeRequested, 0);
    }
  }
}
