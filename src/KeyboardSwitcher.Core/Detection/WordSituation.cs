using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Detection;

/// <summary>What is known about a word besides its keys.</summary>
/// <param name="ActiveLayout">
/// The language whose layout is on, or null if another layout is on. Without it no correction is justified, but the
/// readings are still compared (FR-5).
/// </param>
/// <param name="PhraseLanguage">The language of the previous words of the phrase, or null if it is unknown.</param>
/// <param name="Moment">The end of the word or the middle of it.</param>
/// <param name="Strictness">Normal or careful.</param>
/// <param name="MayBePart">Whether the keys can be the rest of a longer word (FR-60).</param>
/// <param name="IsFrequencyEnough">
/// Whether a short word needs no context if it is one of the most frequent ones. That is so at the start of a phrase,
/// where no context can exist (AL-6).
/// </param>
public readonly record struct WordSituation(
  Language? ActiveLayout,
  Language? PhraseLanguage = null,
  WordMoment Moment = WordMoment.EndOfWord,
  DetectionStrictness Strictness = DetectionStrictness.Normal,
  bool MayBePart = false,
  bool IsFrequencyEnough = false);
