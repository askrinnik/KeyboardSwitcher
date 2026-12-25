namespace KeyboardSwitcher.Core.Rules;

/// <summary>Two rules that cannot be in one set.</summary>
/// <param name="Kind">The reason.</param>
/// <param name="FirstIndex">The position of the earlier rule in the source list.</param>
/// <param name="SecondIndex">The position of the later rule in the source list.</param>
public sealed record WordRuleConflict(WordRuleConflictKind Kind, int FirstIndex, int SecondIndex);
