namespace KeyboardSwitcher.App.Logging;

/// <summary>Where an error came up that no code handled.</summary>
public enum ErrorOrigin
{
  /// <summary>The code of the windows, the tray icon and the sounds.</summary>
  UserInterface,

  /// <summary>A task whose error nobody looked at. The program goes on.</summary>
  Task,

  /// <summary>Any thread. The process ends.</summary>
  Thread,
}
