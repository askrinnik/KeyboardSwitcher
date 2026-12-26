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
}
