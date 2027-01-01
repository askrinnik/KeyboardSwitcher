using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Rules;

/// <summary>The answer of a <see cref="WordRuleSet"/> for one word.</summary>
public readonly record struct WordRuleDecision
{
  private readonly bool _isOtherReading;

  internal WordRuleDecision(WordRule rule, int start, bool isOtherReading)
  {
    Outcome = WordRuleOutcome.Replace;
    Variant = rule.Text;
    Language = rule.VariantLanguage;
    Start = start;
    _isOtherReading = isOtherReading;
  }

  private WordRuleDecision(WordRuleOutcome outcome) => Outcome = outcome;

  /// <summary>What has to happen with the word.</summary>
  public WordRuleOutcome Outcome { get; }

  /// <summary>The text of the rule for a replacement, without the marks around the word. Otherwise null.</summary>
  public string? Variant { get; }

  /// <summary>
  /// The language of the layout to switch to for a replacement, otherwise null. It is the active one if only the letter
  /// case is wrong.
  /// </summary>
  public Language? Language { get; }

  /// <summary>The number of marks before the variant.</summary>
  public int Start { get; }

  internal static WordRuleDecision KeepText { get; } = new(WordRuleOutcome.KeepText);

  /// <summary>
  /// Writes the whole new text: the variant and the marks around it, read in the layout of <see cref="Language"/>. It is
  /// as long as the typed text.
  /// </summary>
  /// <param name="typed">The same text that the decision was made for.</param>
  /// <param name="other">The same other reading that the decision was made for.</param>
  /// <param name="destination">Gets the text.</param>
  /// <exception cref="InvalidOperationException">The outcome is not a replacement.</exception>
  /// <exception cref="ArgumentException">The destination is too short.</exception>
  public void WriteReplacement(ReadOnlySpan<char> typed, ReadOnlySpan<char> other, Span<char> destination)
  {
    if (Variant is null)
    {
      throw new InvalidOperationException("The decision has no replacement.");
    }

    (_isOtherReading ? other : typed).CopyTo(destination);
    Variant.CopyTo(destination[Start..]);
  }

  /// <summary>Hides the text: words of the user must not reach a log (SEC-2).</summary>
  public override string ToString() => nameof(WordRuleDecision);
}
