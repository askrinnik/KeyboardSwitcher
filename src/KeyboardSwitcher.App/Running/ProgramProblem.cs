namespace KeyboardSwitcher.App.Running;

/// <summary>A failure that the user should see. The details are in the log.</summary>
public enum ProgramProblem
{
  /// <summary>The settings file is damaged or cannot be read, so the defaults are used (CFG-2).</summary>
  SettingsNotLoaded,

  /// <summary>Some values of the settings file are not used.</summary>
  SettingsIncomplete,

  /// <summary>The settings cannot be written, for example because the folder is read-only (CFG-1). They apply until the end.</summary>
  SettingsNotSaved,

  /// <summary>A data file is missing or damaged, so there is no automatic correction.</summary>
  DataNotLoaded,

  /// <summary>There is no layout for a language or more than one, so the user has to choose (FR-2).</summary>
  LayoutNotChosen,

  /// <summary>A chosen layout is not installed any more (FR-6).</summary>
  LayoutRemoved,

  /// <summary>Two word rules contradict each other, so the later one is not used (FR-58).</summary>
  RulesInConflict,

  /// <summary>Windows did not install the keyboard hook, so the program does nothing.</summary>
  HookNotInstalled,

  /// <summary>Punto Switcher is running, and both programs would correct the same text (FR-101).</summary>
  PuntoSwitcherRunning,
}
