namespace KeyboardSwitcher.Windows.Startup;

/// <summary>What happened with the path of the autostart at the start of the program.</summary>
public enum AutostartCorrection
{
  /// <summary>
  /// The path stays: it is right, belongs to another copy, or there is none. A temporary copy changes nothing.
  /// </summary>
  NotNeeded,

  /// <summary>The folder was moved, and Windows has the new path now.</summary>
  Corrected,

  /// <summary>The folder was moved, but Windows did not take the new path.</summary>
  Failed,
}
