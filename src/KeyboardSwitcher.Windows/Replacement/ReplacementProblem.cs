namespace KeyboardSwitcher.Windows.Replacement;

/// <summary>A failure while input was sent, for the log.</summary>
public enum ReplacementProblem
{
  /// <summary>An unexpected error. The request ended with a failure.</summary>
  WorkerFailed,

  /// <summary>Windows did not accept all keys that were held, so some keys of the user are lost.</summary>
  KeysLost,

  /// <summary>The key was sent, but Caps Lock is still on, for example because Windows turns it off with Shift.</summary>
  CapsLockStaysOn,

  /// <summary>
  /// The old content of the clipboard is lost, because another program blocked the clipboard for too long or Windows did
  /// not take the content.
  /// </summary>
  ClipboardNotRestored,

  /// <summary>Windows gave no window for the clipboard, so selected text cannot be converted.</summary>
  ClipboardUnavailable,
}
