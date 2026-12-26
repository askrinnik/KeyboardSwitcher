namespace KeyboardSwitcher.App.Tray;

/// <summary>
/// Decides when a menu has to close that did not get the foreground. Windows can refuse it, and then WPF hears nothing
/// about a click elsewhere, so the menu would stay on the screen.
/// </summary>
/// <param name="window">The window of the menu.</param>
/// <param name="findForeground">Returns the window that gets the keys.</param>
/// <param name="wasClickedElsewhere">
/// Whether a button was pressed outside of this process since the last call.
/// </param>
internal sealed class MenuWatch(nint window, Func<nint> findForeground, Func<bool> wasClickedElsewhere)
{
  private readonly nint _foreground = findForeground();

  /// <summary>Whether WPF closes the menu itself.</summary>
  public bool IsInFront => _foreground == window;

  /// <summary>Whether the user has clicked elsewhere or changed the window. The caller asks again and again.</summary>
  public bool MustClose()
  {
    // For a moment no window is in front, and the menu can still get there a little later.
    var now = findForeground();
    return !IsInFront && now != window && (wasClickedElsewhere() || (_foreground != 0 && now != _foreground));
  }
}
