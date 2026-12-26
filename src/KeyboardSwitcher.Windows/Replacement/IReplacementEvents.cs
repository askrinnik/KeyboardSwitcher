namespace KeyboardSwitcher.Windows.Replacement;

/// <summary>
/// Failures that the result of a request does not tell, for the log. The method is called on the replacement thread, on
/// the selection thread and, for released keys, on the input thread inside the keyboard hook, so it only passes the event
/// on.
/// </summary>
public interface IReplacementEvents
{
  /// <summary>Something failed. The thread goes on.</summary>
  /// <param name="problem">The problem.</param>
  /// <param name="exceptionType">
  /// The type of the error, if there is one. The error itself is not given, because its message could contain typed text
  /// (SEC-2).
  /// </param>
  public void OnProblem(ReplacementProblem problem, Type? exceptionType);
}
