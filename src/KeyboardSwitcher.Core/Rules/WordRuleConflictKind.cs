namespace KeyboardSwitcher.Core.Rules;

/// <summary>Why two rules cannot be in one set. Both kinds need the same match type and a word that fits both rules.</summary>
public enum WordRuleConflictKind
{
  /// <summary>The rules do the same, so one of them has no effect.</summary>
  Duplicate,

  /// <summary>The rules have different actions or different variants (FR-58).</summary>
  Contradiction,
}
