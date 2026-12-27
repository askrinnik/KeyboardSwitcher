using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>A settings window that is open or will be. Tests replace it, because a real one appears on the screen.</summary>
internal interface ISettingsWindow
{
  /// <summary>Raised once, when the window is gone.</summary>
  public event EventHandler? Closed;

  /// <summary>Shows the window in front of the others, also if it is minimised or already open.</summary>
  public void BringToFront();

  /// <summary>Goes to a word rule. A rule that does not exist any more changes nothing.</summary>
  public void ShowRule(WordRule rule);

  /// <summary>Goes to a section.</summary>
  /// <param name="section">The class of the section.</param>
  public void ShowSection(Type section);

  /// <summary>Closes the window because the program ends.</summary>
  public void Close();
}
