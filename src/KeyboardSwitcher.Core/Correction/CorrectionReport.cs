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
/// <param name="Mode">The mode of the application at the start.</param>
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
  /// <summary>
  /// The parts that ended before the report, in their order. After a time limit or an interruption the parts that the
  /// worker has not finished are missing.
  /// </summary>
  public IReadOnlyList<CorrectionStep> Steps { get; init; } = [];

  /// <summary>
  /// The process of the application, or null if it is unknown. Only the traces may use it, and only if the user allows
  /// it (TEL-4).
  /// </summary>
  public string? ProcessName { get; init; }

  /// <summary>
  /// Whether the user converted the same word again, for example to bring its other variant back (FR-31). The statistics
  /// count a word only once (FR-115).
  /// </summary>
  public bool IsRepetition { get; init; }

  /// <summary>Whether the text changed. Without a change there is no sound (FR-94).</summary>
  public bool IsTextChanged => Outcome is InputOutcome.Completed or InputOutcome.LayoutNotChanged;
}
