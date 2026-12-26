namespace KeyboardSwitcher.Windows.Input;

/// <summary>A failure of the input thread, for the log and the tray icon.</summary>
public enum InputProblem
{
  /// <summary>An error while a key or a message was handled. The key was passed on, and the state was reset.</summary>
  HandlerFailed,

  /// <summary>Windows did not install the hook again. The next key starts a new attempt.</summary>
  HookNotInstalled,

  /// <summary>
  /// Several new hooks in a row saw no key, so the program does not work in the active window. The attempts go on, but
  /// rarely.
  /// </summary>
  HookNotRecovering,

  /// <summary>Raw Input is missing: mouse clicks do not reset the buffer, and a removed hook is not noticed.</summary>
  RawInputUnavailable,

  /// <summary>Not every notification about the lock screen, the secure desktop and sleep is available.</summary>
  SessionEventsUnavailable,
}
