namespace KeyboardSwitcher.Core.Rules;

/// <summary>Why a rule cannot be created.</summary>
public enum WordRuleError
{
  /// <summary>The rule has no text.</summary>
  EmptyText,

  /// <summary>The text has white space or a control character. They end a word, so the rule would never match.</summary>
  InvalidCharacter,

  /// <summary>"Always this variant" exists only for the whole word (FR-51).</summary>
  VariantNeedsWholeWord,

  /// <summary>
  /// "Always this variant" needs letters of either Russian or English and no others. Otherwise it is unknown which
  /// layout to switch to.
  /// </summary>
  VariantNeedsOneLanguage,

  /// <summary>The action or the match type is not a defined value, for example in a damaged settings file.</summary>
  UndefinedOption,
}
