namespace KeyboardSwitcher.Core.Rules;

/// <summary>What a rule does with its words (FR-50).</summary>
public enum WordRuleAction
{
  /// <summary>The typed text stays as it is: neither the layout nor the letter case changes.</summary>
  DoNotCorrect,

  /// <summary>The word becomes the text of the rule, whichever working layout it was typed in.</summary>
  AlwaysThisVariant,
}
