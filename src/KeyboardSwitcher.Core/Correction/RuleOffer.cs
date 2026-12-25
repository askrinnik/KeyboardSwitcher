namespace KeyboardSwitcher.Core.Correction;

/// <summary>
/// The word for the dialog that offers the rule "do not correct" (FR-54). It must not be written anywhere without the
/// consent of the user, and it is separate from the events for metrics.
/// </summary>
public sealed class RuleOffer
{
  internal RuleOffer(string word) => Word = word;

  /// <summary>The word as the user typed it, with the marks that are keys of the same word.</summary>
  public string Word { get; }

  /// <summary>Hides the word: typed text must not reach a log (SEC-2).</summary>
  public override string ToString() => nameof(RuleOffer);
}
