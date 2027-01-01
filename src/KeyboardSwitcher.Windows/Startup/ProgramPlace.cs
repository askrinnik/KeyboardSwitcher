namespace KeyboardSwitcher.Windows.Startup;

/// <summary>How long the folder of the program will be at its place. This decides whether autostart makes sense there.</summary>
public enum ProgramPlace
{
  /// <summary>A folder on a disk that Windows counts as fixed.</summary>
  Fixed,

  /// <summary>A disk that can be missing when Windows starts: removable or in the network.</summary>
  Removable,

  /// <summary>A folder for temporary files, for example of a program that opens archives. It will be deleted.</summary>
  Temporary,
}
