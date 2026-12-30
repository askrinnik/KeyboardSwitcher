namespace KeyboardSwitcher.Core.Input;

/// <summary>What stands directly before the text cursor. It tells the kind of the character and never the character.</summary>
public enum CursorPlace
{
  /// <summary>Nobody could tell, or a character stands there that the next keys can continue.</summary>
  Unknown,

  /// <summary>Nothing or a new line, so the next word is the first one of a phrase.</summary>
  LineStart,

  /// <summary>Other white space, so the next word is whole, but the words before it are not known.</summary>
  AfterSpace,
}
