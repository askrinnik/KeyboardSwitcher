namespace KeyboardSwitcher.Core.Settings;

/// <summary>The sound of one event.</summary>
/// <param name="IsOn">The switch for this sound.</param>
/// <param name="File">The file of the user, or null for the sound of the program.</param>
public sealed record SoundEventSettings(bool IsOn = true, SoundFile? File = null);
