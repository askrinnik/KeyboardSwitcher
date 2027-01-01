namespace KeyboardSwitcher.App.Settings;

/// <summary>What was found when the settings were loaded.</summary>
public enum SettingsLoadStatus
{
  /// <summary>The file was read. Single values can still have been replaced by their defaults.</summary>
  Loaded,

  /// <summary>There is no file, as on the first start.</summary>
  NoFile,

  /// <summary>A newer version of the program wrote the file. The part that this version knows is loaded.</summary>
  NewerVersion,

  /// <summary>The file is not JSON. The defaults are used and the file is kept under another name (CFG-2).</summary>
  Damaged,

  /// <summary>The file exists but cannot be opened. The defaults are used.</summary>
  Unreadable,
}
