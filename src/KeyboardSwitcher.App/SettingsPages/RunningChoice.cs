namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>An item in the list of the running programs.</summary>
/// <param name="ProcessName">The process name.</param>
/// <param name="Title">The description and the process name.</param>
internal sealed record RunningChoice(string ProcessName, string Title)
{
  /// <summary>A screen reader uses it as the name of the item.</summary>
  public override string ToString() => Title;
}
