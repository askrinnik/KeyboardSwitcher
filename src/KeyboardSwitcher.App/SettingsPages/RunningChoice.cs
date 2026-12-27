namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>An item in the list of the running programs.</summary>
/// <param name="ProcessName">The process name, which is the name of the file.</param>
/// <param name="Name">The name under which people know the program, or the process name again.</param>
internal sealed record RunningChoice(string ProcessName, string Name)
{
  /// <summary>Both names, or only one if they are the same.</summary>
  public string Title => ProgramTitles.Combine(Name, ProcessName);

  /// <summary>A screen reader uses it as the name of the item.</summary>
  public override string ToString() => Title;
}
