namespace KeyboardSwitcher.Core.Rules;

/// <summary>What the rules say about a word.</summary>
public enum WordRuleOutcome
{
  /// <summary>No rule applies, so the algorithm decides.</summary>
  NoRule,

  /// <summary>
  /// The text and its letter case stay. Inside a word it means "do not correct now": the next key can change the answer.
  /// </summary>
  KeepText,

  /// <summary>The word has to be replaced by the variant of a rule.</summary>
  Replace,
}
