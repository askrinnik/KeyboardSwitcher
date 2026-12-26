namespace KeyboardSwitcher.Windows.Shell;

/// <summary>The calls of Windows for <see cref="RunningPrograms"/>. Tests replace them.</summary>
internal interface IProgramWindows
{
  /// <summary>Returns the visible top windows that have a size.</summary>
  public IReadOnlyList<ProgramWindow> FindWindows();

  /// <summary>Returns the path of a program file, or null if Windows refuses it or the process has ended.</summary>
  public string? FindPath(uint processId);

  /// <summary>Returns the description in a program file, or null.</summary>
  public string? FindDescription(string path);
}
