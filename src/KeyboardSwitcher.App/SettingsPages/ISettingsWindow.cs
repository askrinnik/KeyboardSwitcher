namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>A settings window that is open or will be. Tests replace it, because a real one appears on the screen.</summary>
internal interface ISettingsWindow
{
  /// <summary>Raised once, when the window is gone.</summary>
  public event EventHandler? Closed;

  /// <summary>Shows the window in front of the others, also if it is minimised or already open.</summary>
  public void BringToFront();

  public void Close();
}
