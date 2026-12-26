using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.QualityTests;

/// <summary>What the program did with one word of a sample.</summary>
/// <param name="Text">What the user meant: the characters between two boundaries, with the marks that are no boundary.</param>
/// <param name="Screen">The text on the screen after the end of the word.</param>
/// <param name="Language">The language that the user meant.</param>
/// <param name="HasContext">Whether the program had an opinion about earlier words of the sentence.</param>
/// <param name="StartedWrong">Whether the wrong layout was on at the first key of the word.</param>
/// <param name="IsCorrected">Whether the program changed the word at any moment.</param>
/// <param name="IsCorrectedInside">Whether it changed the word before the last key.</param>
/// <param name="IsLetterCaseCorrected">Whether it changed only the letter case and kept the layout (FR-20, FR-21).</param>
/// <param name="IsEndMarkRight">
/// False if the key that ended the word typed another character than the user meant. The program keeps that character
/// (FR-13), so this is a fact about the layouts and not a decision of the program.
/// </param>
/// <param name="HasMarkKeyAtEdge">
/// Whether the first or last key is a letter in the Russian layout and a mark in the English one (FR-16).
/// </param>
internal sealed record WordOutcome(
  string Text,
  string Screen,
  Language Language,
  bool HasContext,
  bool StartedWrong,
  bool IsCorrected,
  bool IsCorrectedInside,
  bool IsLetterCaseCorrected,
  bool IsEndMarkRight,
  bool HasMarkKeyAtEdge)
{
  /// <summary>Whether the text on the screen is what the user meant.</summary>
  public bool IsRight => Screen == Text;

  public int Letters { get; } = Text.Count(char.IsLetter);
}
