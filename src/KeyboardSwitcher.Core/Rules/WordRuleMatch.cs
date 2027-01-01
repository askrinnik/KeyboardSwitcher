namespace KeyboardSwitcher.Core.Rules;

/// <summary>The part of a word that a rule is compared with (FR-51), from the most to the least exact (FR-58).</summary>
public enum WordRuleMatch
{
  /// <summary>The whole word is the text of the rule.</summary>
  WholeWord,

  /// <summary>The word starts with the text of the rule.</summary>
  Start,

  /// <summary>The text of the rule is anywhere in the word.</summary>
  AnyPart,
}
