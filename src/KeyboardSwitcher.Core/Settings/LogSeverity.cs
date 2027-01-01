namespace KeyboardSwitcher.Core.Settings;

/// <summary>The least important messages that the log keeps (LOG-1).</summary>
public enum LogSeverity
{
  /// <summary>Only errors.</summary>
  Error,

  /// <summary>Errors and warnings.</summary>
  Warning,

  /// <summary>Errors, warnings and the usual events.</summary>
  Info,
}
