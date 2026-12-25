using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>One decision for the metrics.</summary>
/// <param name="Moment">
/// The end of a word, for every word that was evaluated. Inside a word only a correction is reported: one report for each
/// letter would tell the length of the word (TEL-4).
/// </param>
/// <param name="SkipReason">Why the word stays, or null if a correction starts.</param>
/// <param name="Mode">The mode of the application.</param>
/// <param name="Duration">The time of the decision alone.</param>
public readonly record struct DecisionReport(
  WordMoment Moment,
  SkipReason? SkipReason,
  ApplicationMode Mode,
  TimeSpan Duration);
