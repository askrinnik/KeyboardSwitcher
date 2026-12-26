namespace KeyboardSwitcher.Windows.Input;

/// <summary>
/// What happened to the keyboard hook, for the log and the tray icon. The methods are called on the input thread, also
/// inside the hook, so they only pass the event on.
/// </summary>
public interface IInputEvents
{
  /// <summary>The watchdog installed a removed hook again (NFR-5).</summary>
  public void OnHookReinstalled();

  /// <summary>
  /// Tab, Enter or a mouse button went to the program, so its focus can move to another field, for example a password
  /// field (SEC-4). The method has to return at once.
  /// </summary>
  public void OnFocusMayMove();

  /// <summary>
  /// A key that can switch the layout went to Windows, for example the second key of Alt+Shift. The switch itself comes a
  /// little later. The method has to return at once.
  /// </summary>
  public void OnLayoutMayChange();

  /// <summary>Something failed. The input thread goes on.</summary>
  /// <param name="problem">The problem.</param>
  /// <param name="exceptionType">
  /// The type of the error, if there is one. The error itself is not given, because its message could contain typed text
  /// (SEC-2).
  /// </param>
  public void OnProblem(InputProblem problem, Type? exceptionType);
}
