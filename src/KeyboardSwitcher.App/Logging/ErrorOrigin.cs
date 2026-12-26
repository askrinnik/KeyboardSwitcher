namespace KeyboardSwitcher.App.Logging;

/// <summary>Where an error came up that no code handled.</summary>
public enum ErrorOrigin
{
  /// <summary>The thread of the windows and the tray icon.</summary>
  UserInterface,

  /// <summary>A task whose error nobody looked at. The program goes on.</summary>
  Task,

  /// <summary>Any thread. The process ends.</summary>
  Thread,
}
