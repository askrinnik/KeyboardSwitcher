namespace KeyboardSwitcher.Windows.Focus;

/// <summary>Asks about the focused field without waiting for the answer.</summary>
internal interface IFieldQuestions
{
  /// <summary>Asks. Earlier questions that nobody has started to answer are dropped.</summary>
  /// <param name="question">The number that comes back with the answer.</param>
  /// <param name="window">The focused window.</param>
  public void Ask(long question, nint window);
}
