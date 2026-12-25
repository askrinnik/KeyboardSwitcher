using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.QualityTests;

/// <summary>What one word leaves for the next one. The default value is the start of a sentence.</summary>
/// <param name="IsLayoutWrong">Whether the layout that is on is not the one that the user believes to be on.</param>
/// <param name="PhraseLanguage">
/// The context: the language of the last decision that had one. It can be wrong, because the program does not know what
/// the user meant.
/// </param>
internal readonly record struct TypingState(bool IsLayoutWrong, Language? PhraseLanguage);
