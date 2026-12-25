namespace KeyboardSwitcher.Core.Correction;

/// <summary>Why a word is not corrected.</summary>
public enum SkipReason
{
  /// <summary>Nothing speaks against the text. This is not a refusal, so it does not belong to the skipped corrections.</summary>
  NotNeeded,

  /// <summary>A rule keeps the text, or could keep it after more letters.</summary>
  Rule,

  /// <summary>The mode of the application does not allow a correction at this moment.</summary>
  Mode,

  /// <summary>Another layout than the two working ones is on (FR-5).</summary>
  ForeignLayout,

  /// <summary>The other reading is better, but not by enough (AL-4).</summary>
  LowConfidence,

  /// <summary>
  /// The other reading is good enough for usual text, but the word looks like a part of an address, a path, an
  /// identifier or an abbreviation (FR-17).
  /// </summary>
  ProtectedText,
}
