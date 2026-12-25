using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>
/// What touches a word. A mark such as <c>_</c> or <c>/</c> ends a word, so the parts of an identifier or a path arrive
/// one by one, and only the marks show that they belong together (FR-17). The default value is a word between spaces.
/// </summary>
/// <param name="Before">
/// The character on the screen directly before the word, or <see cref="KeyboardLayout.NoCharacter"/> if it is white
/// space or unknown. It is always the character of a boundary key.
/// </param>
/// <param name="After">
/// The character of the boundary key that ended the word, or <see cref="KeyboardLayout.NoCharacter"/> for white space,
/// Enter, Tab and an unfinished word.
/// </param>
/// <param name="JoinedLayout">
/// The language of the layout in which the text directly before <paramref name="Before"/> is on the screen, after its
/// correction. Null if there is no word without white space between them.
/// </param>
public readonly record struct WordSurroundings(
  char Before = KeyboardLayout.NoCharacter,
  char After = KeyboardLayout.NoCharacter,
  Language? JoinedLayout = null)
{
  /// <summary>Hides the characters: typed text must not reach a log (SEC-2).</summary>
  public override string ToString() => nameof(WordSurroundings);
}
