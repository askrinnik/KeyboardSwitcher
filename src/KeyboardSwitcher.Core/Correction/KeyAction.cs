namespace KeyboardSwitcher.Core.Correction;

/// <summary>What the keyboard hook does with a key event.</summary>
public enum KeyAction
{
  /// <summary>The program with the focus gets the event.</summary>
  Pass,

  /// <summary>
  /// The event is swallowed. If the user's text needs it, the engine sends it later with one of its
  /// <see cref="ICorrectionCommands"/>.
  /// </summary>
  Hold,
}
