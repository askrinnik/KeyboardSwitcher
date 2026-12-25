namespace KeyboardSwitcher.App.Settings;

/// <summary>Why the settings were not saved. The old file is unchanged.</summary>
public enum SettingsSaveError
{
  /// <summary>The program may not write to its folder (CFG-1).</summary>
  NoWriteAccess,

  /// <summary>Another failure, for example a full disk or a file that another program has open.</summary>
  WriteFailed,
}
