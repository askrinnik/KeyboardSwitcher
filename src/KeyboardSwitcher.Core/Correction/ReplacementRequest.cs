using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>Replaces the text before the cursor and changes the layout.</summary>
/// <remarks>
/// One step sends everything up to the boundary, so that no other key can come between:
/// <code>
/// release HeldModifiers, Backspace x CharactersToDelete, Text, press HeldModifiers again, boundary
/// </code>
/// The layout and Caps Lock follow. The key that triggered the request is not a part of the text on the screen: inside a
/// word its character is the last one of <see cref="Text"/>, at the end of a word it is the boundary.
/// </remarks>
public sealed class ReplacementRequest : InputRequest
{
  internal ReplacementRequest()
  {
  }

  /// <summary>The field that must still have the focus (NFR-4).</summary>
  public required FieldIdentity Field { get; init; }

  /// <summary>The number of characters before the cursor to delete.</summary>
  public required int CharactersToDelete { get; init; }

  /// <summary>The new text.</summary>
  public required string Text { get; init; }

  /// <summary>Space, Enter or Tab after the text, sent as a key with the modifiers of the user (FR-14). Otherwise null.</summary>
  public KeyEvent? BoundaryKey { get; init; }

  /// <summary>
  /// A mark after the text, or <see cref="KeyboardLayout.NoCharacter"/>. It is always sent as a character, because the
  /// change of the layout can overtake a key and change its character.
  /// </summary>
  public char BoundaryMark { get; init; } = KeyboardLayout.NoCharacter;

  /// <summary>
  /// The layout to switch to, also if it is on already. Null leaves the layout as it is: the text goes back to a foreign
  /// layout, and the program switches only to the working ones (FR-3).
  /// </summary>
  public required Language? TargetLayout { get; init; }

  /// <summary>Whether Caps Lock has to be turned off (FR-20).</summary>
  public bool MustTurnCapsLockOff { get; init; }

  /// <summary>
  /// The modifiers that are down in the focused program. An automatic correction has at most Shift, a hotkey its own
  /// modifiers. Their release arrives as a held key later.
  /// </summary>
  public HotkeyModifiers HeldModifiers { get; init; }

  /// <summary>The technical options of the application (FR-43).</summary>
  public required ApplicationBehavior Behavior { get; init; }
}
