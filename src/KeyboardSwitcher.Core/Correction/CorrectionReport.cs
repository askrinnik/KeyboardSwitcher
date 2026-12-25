using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>The end of one correction for sounds, log, metrics and statistics. It says nothing about the word (TEL-4).</summary>
/// <param name="Kind">What changed the text.</param>
/// <param name="Outcome">How it ended.</param>
/// <param name="From">The layout of the old text, or null for a foreign or unknown one.</param>
/// <param name="To">The layout of the new text, or null for a foreign or unknown one.</param>
/// <param name="Reason">Why the program corrected, or null for a hotkey.</param>
/// <param name="Moment">When the program corrected, or null for a hotkey.</param>
/// <param name="Mode">The mode of the application.</param>
/// <param name="Duration">The time from the key to the end.</param>
public readonly record struct CorrectionReport(
  CorrectionKind Kind,
  InputOutcome Outcome,
  Language? From,
  Language? To,
  CorrectionReason? Reason,
  WordMoment? Moment,
  ApplicationMode Mode,
  TimeSpan Duration)
{
  /// <summary>Whether the text changed. Without a change there is no sound (FR-94).</summary>
  public bool IsTextChanged => Outcome is InputOutcome.Completed or InputOutcome.LayoutNotChanged;
}
