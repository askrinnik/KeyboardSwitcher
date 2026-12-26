using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Replacement;

/// <summary>
/// What the replacement needs from Windows. Tests replace it, because real input goes to the program of the user. Except
/// for <see cref="Wait"/> and <see cref="WaitForMessageLoop"/> every member can be called on every thread and waits for no
/// other program.
/// </summary>
internal interface IReplacementSystem : IDisposable
{
  /// <summary>Sends events in one step, so that no other input comes between.</summary>
  /// <returns>How many events, from the first one, Windows accepted.</returns>
  public int Send(ReadOnlySpan<User32.Input> events);

  /// <summary>Whether a key is down for the programs. A key that the hook has swallowed is not.</summary>
  public bool IsKeyDown(byte virtualKey);

  public bool IsCapsLockOn();

  /// <summary>Returns the window that gets the keys, or zero.</summary>
  public nint FindFocusedWindow();

  /// <summary>Whether a window or its top window is in the foreground.</summary>
  public bool IsInForeground(nint window);

  /// <summary>
  /// Returns the layout that is on in a window, or zero if that is unknown. Zero means the window that gets the keys.
  /// </summary>
  public nint GetActiveLayout(nint window);

  /// <summary>Asks a window to change the layout.</summary>
  /// <returns>False if the window does not exist or may not be asked.</returns>
  public bool RequestLayout(nint window, nint layout);

  /// <summary>Waits until the program of a window looks for its next message. Only for the replacement thread.</summary>
  /// <returns>False if it does not do so in time, or if it may not be asked.</returns>
  public bool WaitForMessageLoop(nint window, TimeSpan timeout);

  /// <summary>Returns the virtual key of a key in a layout, or zero.</summary>
  public byte GetVirtualKey(PhysicalKey key, nint layout);

  /// <summary>Waits on the replacement thread, exactly also for one millisecond.</summary>
  public void Wait(TimeSpan time);
}
