namespace KeyboardSwitcher.Windows.Startup;

/// <summary>
/// The value of this program among the ones that Windows starts with the session. Tests replace it, because the real one
/// changes the computer of the user. All methods can throw the exceptions of <see cref="RunKey.IsFailure"/>.
/// </summary>
internal interface IRunKey
{
  /// <summary>Returns the command, or null if there is none.</summary>
  public string? ReadCommand();

  public void WriteCommand(string command);

  public void DeleteCommand();

  /// <summary>Whether the user has turned the entry off in Windows. The command stays there.</summary>
  public bool IsBlockedByWindows();
}
