using System.IO;

namespace KeyboardSwitcher.App.Running;

/// <summary>
/// The mark that the program runs in this user session, and the way of a second instance to ask the first one for its
/// settings window (FR-100). Windows removes both with the process, however that ends.
/// </summary>
/// <remarks>
/// The request is a named event. It carries no data, other sessions and other users cannot reach it, and it keeps a request
/// that comes before the first instance listens. A window message would be lost then, because the window does not exist yet.
/// </remarks>
internal sealed class ProgramInstance : IDisposable
{
  private readonly Lock _lock = new();
  private readonly EventWaitHandle? _request;

  // Only its existence counts. Nobody owns it, because an owner would have to be one thread.
  private readonly Mutex? _mark;
  private RegisteredWaitHandle? _wait;
  private bool _isDisposed;

  /// <summary>Sets the mark.</summary>
  /// <param name="name">The name of the mark.</param>
  public ProgramInstance(string name)
  {
    // Before the mark: who finds the mark of the first instance can be sure that the event exists too.
    _request = OpenRequest(name);
    try
    {
      _mark = new Mutex(initiallyOwned: false, $@"Local\{name}", out var isNew);
      IsOnlyOne = isNew;
    }
    catch (UnauthorizedAccessException)
    {
      // Another user started it in this session, for example as administrator.
    }
  }

  /// <summary>Whether no other instance runs.</summary>
  public bool IsOnlyOne { get; }

  /// <summary>Whether the other instance can be asked. It cannot if it has other rights.</summary>
  public bool CanRequestSettings => _request is not null && _mark is not null;

  /// <summary>Asks the other instance to open its settings. It returns at once and does not tell whether that happens.</summary>
  public void RequestSettings() => _request?.Set();

  /// <summary>
  /// Waits for the requests of other instances, without a thread of its own. One that came before counts too; several at
  /// the same time can count as one.
  /// </summary>
  /// <param name="onRequested">Called on a thread of the thread pool, in rare cases also just after the end.</param>
  public void Listen(Action onRequested)
  {
    lock (_lock)
    {
      if (!_isDisposed && _request is not null)
      {
        _wait = ThreadPool.RegisterWaitForSingleObject(
          _request, (_, _) => onRequested(), null, Timeout.Infinite, executeOnlyOnce: false);
      }
    }
  }

  public void Dispose()
  {
    lock (_lock)
    {
      _isDisposed = true;

      // It does not wait for a call that is running.
      _wait?.Unregister(null);
      _mark?.Dispose();
      _request?.Dispose();
    }
  }

  private static EventWaitHandle? OpenRequest(string name)
  {
    try
    {
      return new(
        initialState: false,
        EventResetMode.AutoReset,
        $"{name}.OpenSettings",
        new NamedWaitHandleOptions { CurrentSessionOnly = true, CurrentUserOnly = true });
    }
    catch (Exception exception) when (exception
      is UnauthorizedAccessException or WaitHandleCannotBeOpenedException or IOException)
    {
      // It belongs to a program with other rights. The mark still works without it.
      return null;
    }
  }
}
