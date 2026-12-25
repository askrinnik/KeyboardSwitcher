using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.QualityTests;

/// <summary>The part of a <see cref="CorrectionDecision"/> that the simulation needs.</summary>
/// <param name="CorrectedTo">
/// The language of the layout after a correction, or null without one. It is the active one if only the letter case
/// changes.
/// </param>
/// <param name="Phrase">The context for the next word.</param>
internal readonly record struct Verdict(Language? CorrectedTo, PhraseContext Phrase);
