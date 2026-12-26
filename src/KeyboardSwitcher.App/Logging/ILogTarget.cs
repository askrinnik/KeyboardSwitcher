using KeyboardSwitcher.Core.Settings;
using Microsoft.Extensions.Logging;

namespace KeyboardSwitcher.App.Logging;

/// <summary>The place of the log entries. Only the log thread calls it, and no method throws.</summary>
internal interface ILogTarget
{
  /// <summary>Writes one entry.</summary>
  /// <returns>False if the entry is lost.</returns>
  public bool TryWrite(DateTimeOffset time, LogLevel level, string text, LogSettings settings);

  /// <summary>Deletes what is older than the number of days in the settings (LOG-4).</summary>
  public void DeleteOld(DateOnly today, LogSettings settings);

  /// <summary>Closes the file. The next entry opens it again.</summary>
  public void Close();
}
