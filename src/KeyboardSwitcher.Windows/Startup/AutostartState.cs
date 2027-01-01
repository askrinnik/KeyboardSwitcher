namespace KeyboardSwitcher.Windows.Startup;

/// <summary>Whether Windows starts the program with the session.</summary>
public enum AutostartState
{
  /// <summary>Windows does not start the program, or the value cannot be read.</summary>
  Off,

  /// <summary>Windows starts this program.</summary>
  On,

  /// <summary>The program asks for the start, but the user has turned it off in the Task Manager or the settings of Windows.</summary>
  BlockedByWindows,

  /// <summary>Windows starts a copy of the program in another folder.</summary>
  OtherCopy,
}
