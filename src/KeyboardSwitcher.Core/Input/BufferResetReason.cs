namespace KeyboardSwitcher.Core.Input;

/// <summary>
/// Why the input buffer forgot its content, for the metric <c>buffer.resets</c>. After each of these events the program
/// does not know which text stands before the cursor.
/// </summary>
public enum BufferResetReason
{
  /// <summary>Delete, an arrow key, Home, End, Page Up or Page Down (FR-61).</summary>
  Navigation,

  /// <summary>A shortcut with Ctrl, Alt or Win (FR-62), also Ctrl+Backspace.</summary>
  Shortcut,

  /// <summary>Another key with an unknown effect on the text, for example Esc.</summary>
  OtherKey,

  /// <summary>A mouse click (FR-63).</summary>
  Mouse,

  /// <summary>Another window or input field (FR-64).</summary>
  Focus,

  /// <summary>The field turned out to be a password field (SEC-4).</summary>
  PasswordField,

  /// <summary>The replacement of a text failed or was cancelled, so an unknown part of it is on the screen.</summary>
  ReplacementFailed,

  /// <summary>The lock screen or the secure desktop was shown (SEC-5).</summary>
  SessionLock,

  /// <summary>The working layouts were changed, so the languages of the typed keys have no meaning any more.</summary>
  LayoutsChanged,

  /// <summary>An error in the program or a removed hook, so keys may be missing.</summary>
  Failure,

  /// <summary>More keys without a word boundary, or more boundary characters after a word, than the buffer holds.</summary>
  Overflow,
}
