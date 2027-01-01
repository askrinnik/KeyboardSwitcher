namespace KeyboardSwitcher.Core.Input;

/// <summary>What a key does with the text before the cursor, if no Ctrl, Alt or Win is held.</summary>
public enum KeyClass
{
  /// <summary>
  /// An unknown effect: Esc, Insert, F1 to F24, the menu key, keys of input methods, and characters that another program
  /// sends without a key.
  /// </summary>
  Other,

  /// <summary>A key that types a character, a dead key included. The layout tells whether it ends the word.</summary>
  Text,

  /// <summary>Enter. It has no character, but it ends the word.</summary>
  Enter,

  /// <summary>Tab. It has no character, but it ends the word.</summary>
  Tab,

  /// <summary>Backspace, which deletes the text before the cursor.</summary>
  Backspace,

  /// <summary>Delete and the keys that move the cursor (FR-61), also on the keypad without Num Lock.</summary>
  Navigation,

  /// <summary>Print Screen keeps the text with every modifier (FR-66).</summary>
  PrintScreen,

  /// <summary>No effect on the text: the modifiers alone, the lock keys, sound and media keys.</summary>
  Neutral,
}
