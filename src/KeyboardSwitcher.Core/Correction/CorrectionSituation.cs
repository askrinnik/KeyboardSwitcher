using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>What a <see cref="WordCorrector"/> needs to know about a word besides its keys.</summary>
/// <param name="ActiveLayout">The language whose layout is on, or null if another layout is on (FR-5).</param>
/// <param name="Phrase">The context that the decision about the previous word returned.</param>
/// <param name="Moment">The end of the word or the middle of it (FR-10).</param>
/// <param name="Surroundings">What touches the word (FR-17).</param>
/// <param name="Mode">The mode of the application (FR-40).</param>
/// <param name="IsLetterCaseCorrectionOn">Whether the user wants the correction of the letter case (FR-23).</param>
/// <param name="IsCapsLockOn">Whether Caps Lock is on now. The keys of the word have their own state.</param>
/// <param name="MayBePart">
/// Whether the keys can be the rest of a longer word (FR-60). Then only a long known word is corrected, and neither the
/// rules nor the letter case, which are about whole words, change anything. The letter case follows only if the layout of
/// the word is corrected too, because then the known word is a whole one.
/// </param>
/// <param name="IsPhraseStart">
/// Whether no word of the phrase stands before this one, and the application is no terminal. Then a very frequent short
/// word needs no context in the normal mode (AL-6).
/// </param>
/// <param name="IsBeforeSpace">Whether a space ends the word, and not Enter, Tab or a mark.</param>
/// <param name="IsLayoutCorrected">Whether the program has corrected the layout of this word already (FR-10).</param>
public readonly record struct CorrectionSituation(
  Language? ActiveLayout,
  PhraseContext Phrase = default,
  WordMoment Moment = WordMoment.EndOfWord,
  WordSurroundings Surroundings = default,
  ApplicationMode Mode = ApplicationMode.Normal,
  bool IsLetterCaseCorrectionOn = true,
  bool IsCapsLockOn = false,
  bool MayBePart = false,
  bool IsLayoutCorrected = false,
  bool IsPhraseStart = false,
  bool IsBeforeSpace = false);
