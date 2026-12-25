using KeyboardSwitcher.Core.Detection;

namespace KeyboardSwitcher.Core.Rules;

/// <summary>What the rules need to know about a word besides its readings.</summary>
/// <param name="Moment">The end of the word or the middle of it (FR-56).</param>
/// <param name="IsCapsLockOn">Whether Caps Lock is on (FR-57).</param>
/// <param name="IsAfterCapitals">
/// Whether the previous word of the phrase is in capitals and in the language of the layout in which this word was typed
/// (FR-57).
/// </param>
public readonly record struct WordRuleSituation(
  WordMoment Moment = WordMoment.EndOfWord,
  bool IsCapsLockOn = false,
  bool IsAfterCapitals = false);
