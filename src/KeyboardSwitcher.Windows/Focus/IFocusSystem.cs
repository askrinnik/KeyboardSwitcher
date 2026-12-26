namespace KeyboardSwitcher.Windows.Focus;

/// <summary>
/// The windows of Windows. Tests replace it. Everything is called on the focus thread, and no member waits for another
/// program or reads a title.
/// </summary>
internal interface IFocusSystem
{
  /// <summary>Returns the window that gets the keys now.</summary>
  public FocusTarget FindTarget();

  /// <summary>Describes a window, or returns null if it does not exist any more.</summary>
  public WindowFacts? Describe(FocusTarget target);

  /// <summary>Whether a window is the top window or inside of it.</summary>
  public bool IsInside(nint window, nint topWindow);

  /// <summary>
  /// Starts the notifications. They are delivered in the message loop of the calling thread.
  /// </summary>
  /// <returns>Whether all of them work.</returns>
  public bool StartEvents(FocusEventHandler onEvent);

  public void StopEvents();
}
