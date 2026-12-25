namespace KeyboardSwitcher.Core.Settings;

/// <summary>Why a combination of keys cannot be a hotkey (FR-36).</summary>
public enum HotkeyError
{
  /// <summary>There are only modifiers.</summary>
  NoKey,

  /// <summary>The text names a key that does not exist or that hotkeys do not support.</summary>
  UnknownKey,

  /// <summary>The key types or edits text, so it needs Ctrl, Alt or Win. Shift is not enough.</summary>
  NeedsModifier,

  /// <summary>Windows or almost every program needs the combination, for example Alt+Tab or Ctrl+C.</summary>
  Reserved,

  /// <summary>Another action has the same combination.</summary>
  UsedTwice,
}
