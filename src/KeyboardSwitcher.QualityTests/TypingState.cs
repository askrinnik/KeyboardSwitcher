using KeyboardSwitcher.Core.Correction;

namespace KeyboardSwitcher.QualityTests;

/// <summary>What one word leaves for the next one. The default value is the start of a sentence.</summary>
/// <param name="IsLayoutWrong">Whether the layout that is on is not the one that the user believes to be on.</param>
/// <param name="Phrase">
/// The context that the last decision returned. It can be wrong, because the program does not know what the user meant.
/// </param>
internal readonly record struct TypingState(bool IsLayoutWrong, PhraseContext Phrase);
