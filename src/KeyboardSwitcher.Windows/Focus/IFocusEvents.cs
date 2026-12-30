using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Windows.Layouts;

namespace KeyboardSwitcher.Windows.Focus;

/// <summary>
/// What the focus thread found out. The methods are called on that thread, one after another, so they only pass the
/// event on: the calls for the engine go to the input thread in the same order.
/// </summary>
public interface IFocusEvents
{
  /// <summary>The focus may have moved, or more is known about the field.</summary>
  /// <param name="focus">The focus, for the engine together with the timestamp of the layout.</param>
  /// <param name="layout">The layout of the window. The entry in the keyboard list is for the icon (FR-70).</param>
  public void OnFocusChanged(FocusSnapshot focus, LayoutReading layout);

  /// <summary>
  /// The layout of the same window was read again. Every reading comes, because the engine compares the timestamps.
  /// </summary>
  public void OnLayoutRead(LayoutReading layout);

  /// <summary>The keyboard list or a working layout changed, so the engine needs another configuration (FR-6).</summary>
  public void OnLayoutsChanged(LayoutSnapshot layouts);

  /// <summary>The answer to <see cref="FocusThread.AskAboutCursor"/>. Without a useful one nothing is reported.</summary>
  /// <param name="question">The number of the question.</param>
  /// <param name="place">What stands before the cursor.</param>
  public void OnCursorFound(long question, CursorPlace place);

  /// <summary>Something failed. The focus thread goes on.</summary>
  /// <param name="problem">The problem.</param>
  /// <param name="exceptionType">
  /// The type of the error, if there is one. The error itself is not given, because its message could contain data of
  /// another program (SEC-3).
  /// </param>
  public void OnProblem(FocusProblem problem, Type? exceptionType);
}
