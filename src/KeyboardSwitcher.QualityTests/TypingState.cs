using KeyboardSwitcher.Core.Correction;

namespace KeyboardSwitcher.QualityTests;

/// <summary>What one word leaves for the next one. The default value is the start of a sentence.</summary>
/// <param name="IsLayoutWrong">Whether the layout that is on is not the one that the user believes to be on.</param>
/// <param name="Phrase">
/// The context that the last decision returned. It can be wrong, because the program does not know what the user meant.
/// </param>
/// <param name="MayBePart">Whether the next word can be the rest of a longer one, after the deletion of unknown text.</param>
/// <param name="HasWordBefore">Whether the sentence has begun, also with a word that tells no language.</param>
internal readonly record struct TypingState(bool IsLayoutWrong, PhraseContext Phrase, bool MayBePart = false, bool HasWordBefore = false);
