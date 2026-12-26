namespace KeyboardSwitcher.App.Running;

/// <summary>
/// The mark that the program runs in this user session (FR-100). Windows removes it with the process, however that ends.
/// </summary>
internal sealed class ProgramInstance : IDisposable
{
  // Only its existence counts. Nobody owns it, because an owner would have to be one thread.
  private readonly Mutex? _mark;

  /// <summary>Sets the mark.</summary>
  /// <param name="name">The name of the mark.</param>
  public ProgramInstance(string name)
  {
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

  public void Dispose() => _mark?.Dispose();
}
