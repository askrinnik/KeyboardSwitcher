using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Detection;

/// <summary>The language that is meant by the keys of a word. It holds nothing of the word itself (SEC-2).</summary>
/// <param name="Language">The language of the better reading, or null if both are equally good.</param>
/// <param name="Margin">
/// How much better this reading is. It is a difference of natural logarithms, never negative, and does not depend on the
/// active layout.
/// </param>
/// <param name="IsCorrectionJustified">
/// True if the word was typed in the wrong layout with enough certainty. <paramref name="Language"/> is then never the
/// language of the active layout.
/// </param>
public readonly record struct LanguageDecision(Language? Language, double Margin, bool IsCorrectionJustified);
