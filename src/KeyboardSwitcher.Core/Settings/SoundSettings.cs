namespace KeyboardSwitcher.Core.Settings;

/// <summary>The sound effects (FR-90 to FR-92).</summary>
public sealed record SoundSettings
{
  /// <summary>The sounds of a new installation.</summary>
  public static SoundSettings Default { get; } = new();

  /// <summary>The switch for all sounds.</summary>
  public bool IsOn { get; init; } = true;

  /// <summary>The program corrected something itself.</summary>
  public SoundEventSettings AutoCorrection { get; init; } = new();

  /// <summary>The user pressed a hotkey.</summary>
  public SoundEventSettings Hotkey { get; init; } = new();
}
