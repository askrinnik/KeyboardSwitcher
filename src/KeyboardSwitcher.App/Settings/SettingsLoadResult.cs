using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Settings;

/// <summary>The loaded settings. They are always usable.</summary>
/// <param name="Settings">The settings.</param>
/// <param name="Status">What was found.</param>
/// <param name="Problems">The values that are not used.</param>
/// <param name="CopyName">The name of the kept copy of a damaged file, or null if there is none.</param>
public sealed record SettingsLoadResult(
  AppSettings Settings,
  SettingsLoadStatus Status,
  IReadOnlyList<SettingsProblem> Problems,
  string? CopyName = null);
