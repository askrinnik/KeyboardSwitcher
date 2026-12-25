namespace KeyboardSwitcher.Core.Input;

/// <summary>Whether the program may work in the focused field.</summary>
public enum FieldState
{
  /// <summary>Not known yet, or no answer. It counts as a password field until the answer comes (SEC-4).</summary>
  Unknown,

  /// <summary>Usual text.</summary>
  Text,

  /// <summary>A password field (SEC-4).</summary>
  Password,

  /// <summary>A window of an administrator, which the program cannot send input to.</summary>
  Elevated,
}
