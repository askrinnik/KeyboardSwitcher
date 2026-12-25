namespace KeyboardSwitcher.App.Settings;

/// <summary>Why a value of the settings file is not used, if the setting has no error type of its own.</summary>
public enum SettingsProblemReason
{
  /// <summary>The value has a wrong type, is outside the limits or is unknown to this version.</summary>
  InvalidValue,

  /// <summary>An earlier value is the same, and it may exist only once.</summary>
  Duplicate,
}
