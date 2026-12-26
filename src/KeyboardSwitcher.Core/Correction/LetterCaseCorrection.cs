namespace KeyboardSwitcher.Core.Correction;

/// <summary>What is wrong with the letter case of a word.</summary>
public enum LetterCaseCorrection
{
  /// <summary>The word stays as it is.</summary>
  None,

  /// <summary>
  /// The word was typed with an accidental Caps Lock (FR-20). Caps Lock has to be turned off if it is still on.
  /// </summary>
  CapsLock,

  /// <summary>
  /// Shift was held for two letters instead of one (FR-21). A name such as <c>IEnumerable</c> has the same shape, so the
  /// word may be replaced only if the word list has it.
  /// </summary>
  LongShift,

  /// <summary>
  /// Like <see cref="LongShift"/>, but only one lower-case letter follows. A slip and a unit such as <c>МГц</c> have the
  /// same shape, so the word may be replaced only if it is a usual one.
  /// </summary>
  PossibleLongShift,
}
