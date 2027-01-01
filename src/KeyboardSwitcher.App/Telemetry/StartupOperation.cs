namespace KeyboardSwitcher.App.Telemetry;

/// <summary>A part of the start of the program.</summary>
public enum StartupOperation
{
  /// <summary>Reads the settings file.</summary>
  LoadSettings,

  /// <summary>Reads the word lists and the trigram models of both languages.</summary>
  LoadDictionaries,

  /// <summary>Starts to get the keys.</summary>
  InstallHook,
}
