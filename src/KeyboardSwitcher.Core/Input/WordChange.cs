namespace KeyboardSwitcher.Core.Input;

/// <summary>
/// The last replacement of a word. The buffer only keeps the value with the word, also when the user leaves the word and
/// comes back to it with Backspace.
/// </summary>
public enum WordChange
{
  /// <summary>The word is as typed.</summary>
  None,

  /// <summary>The program corrected the word.</summary>
  Automatic,

  /// <summary>The user took an automatic correction back (FR-30), so the word is not corrected again (FR-18).</summary>
  Undone,

  /// <summary>The user converted the word, or brought a correction back that was undone (FR-31).</summary>
  Manual,
}
