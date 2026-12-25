namespace KeyboardSwitcher.Core.Correction;

/// <summary>Why a word is corrected.</summary>
public enum CorrectionReason
{
  /// <summary>The algorithm found the wrong layout. The letter case may be corrected in the same step.</summary>
  Algorithm,

  /// <summary>A rule "always this variant" applies.</summary>
  Rule,

  /// <summary>The layout is right and only the letter case is corrected.</summary>
  LetterCase,
}
