namespace KeyboardSwitcher.Core.Rules;

/// <summary>The part of a word that a rule is compared with (FR-51), from the most to the least exact (FR-58).</summary>
public enum WordRuleMatch
{
  WholeWord,
  Start,
  AnyPart,
}
