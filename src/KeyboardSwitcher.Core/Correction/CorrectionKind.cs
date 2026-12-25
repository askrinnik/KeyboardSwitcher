namespace KeyboardSwitcher.Core.Correction;

/// <summary>What changed the text. It decides about the sound (FR-90): automatic, or by a hotkey.</summary>
public enum CorrectionKind
{
  /// <summary>The program corrected a word.</summary>
  Automatic,

  /// <summary>The user took an automatic correction back (FR-30).</summary>
  Undo,

  /// <summary>The user converted a word, or brought its other variant back (FR-31).</summary>
  Manual,

  /// <summary>The user converted the selected text (FR-33).</summary>
  Selection,
}
