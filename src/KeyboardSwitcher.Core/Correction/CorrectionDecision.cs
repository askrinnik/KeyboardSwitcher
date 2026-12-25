using System.Diagnostics.CodeAnalysis;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>
/// The decision about one word. It holds nothing of the word itself (SEC-2): the new text is only in the span of the
/// caller.
/// </summary>
public readonly record struct CorrectionDecision
{
  /// <summary>Why the word is corrected, or null if it stays.</summary>
  public CorrectionReason? Reason { get; private init; }

  /// <summary>Why the word stays, or null if it is corrected.</summary>
  public SkipReason? SkipReason { get; private init; }

  /// <summary>
  /// The language of the layout that has to be on after the correction (FR-11), or null without one. It is the active
  /// one if only the letter case changes.
  /// </summary>
  public Language? Language { get; private init; }

  /// <summary>Whether Caps Lock was on by accident and has to be turned off (FR-20).</summary>
  public bool MustTurnCapsLockOff { get; private init; }

  /// <summary>
  /// The context for the next word. Inside a word, and when the word says nothing reliable, it is the one that was given.
  /// </summary>
  public PhraseContext Phrase { get; private init; }

  /// <summary>Whether the text has to be replaced.</summary>
  [MemberNotNullWhen(true, nameof(Reason), nameof(Language))]
  [MemberNotNullWhen(false, nameof(SkipReason))]
  public bool IsCorrection => Reason is not null;

  internal static CorrectionDecision Skip(SkipReason reason, PhraseContext phrase) =>
    new() { SkipReason = reason, Phrase = phrase };

  internal static CorrectionDecision Correct(
    CorrectionReason reason,
    Language language,
    PhraseContext phrase,
    bool mustTurnCapsLockOff = false) =>
    new() { Reason = reason, Language = language, Phrase = phrase, MustTurnCapsLockOff = mustTurnCapsLockOff };
}
