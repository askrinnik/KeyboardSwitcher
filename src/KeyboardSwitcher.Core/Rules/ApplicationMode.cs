namespace KeyboardSwitcher.Core.Rules;

/// <summary>How the program behaves in an application (FR-40).</summary>
public enum ApplicationMode
{
  /// <summary>Corrects inside a word and at its end.</summary>
  Normal,

  /// <summary>Corrects only at the end of a word, only with very high confidence, and never the letter case (FR-23).</summary>
  Careful,

  /// <summary>Corrects only when the user presses a hotkey.</summary>
  ManualOnly,

  /// <summary>Does nothing, the hotkeys included.</summary>
  Off,
}
