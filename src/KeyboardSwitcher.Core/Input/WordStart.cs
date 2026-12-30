namespace KeyboardSwitcher.Core.Input;

/// <summary>What the buffer knows about the place where a word begins.</summary>
public enum WordStart
{
  /// <summary>
  /// The word is the first input after a reset. It is usually a whole word, for example in a new field, and the PRD
  /// treats it as one (section 3). It can also continue a word that the user clicked into.
  /// </summary>
  Unknown,

  /// <summary>
  /// A boundary was typed directly before the word, or the program with the text told that one is there, so the word is
  /// whole.
  /// </summary>
  AfterBoundary,

  /// <summary>
  /// Backspace deleted text that the buffer did not know, and all keys since then are known. The field can be empty now,
  /// or the keys continue a word that is left. Only a long known word is corrected automatically (AL-4).
  /// </summary>
  AfterDeletion,

  /// <summary>
  /// Keys of the word are missing in the buffer, so a correction would change only a part of it. The word is never
  /// corrected automatically (AL-4).
  /// </summary>
  InsideText,
}
