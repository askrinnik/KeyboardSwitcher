namespace KeyboardSwitcher.Core.Settings;

/// <summary>The log files (LOG-1 to LOG-4).</summary>
public sealed record LogSettings
{
  /// <summary>The smallest value of <see cref="DaysToKeep"/>.</summary>
  public const int MinDaysToKeep = 1;

  /// <summary>The largest value of <see cref="DaysToKeep"/>.</summary>
  public const int MaxDaysToKeep = 365;

  /// <summary>The smallest value of <see cref="FileSizeLimitMegabytes"/>.</summary>
  public const int MinFileSizeLimitMegabytes = 1;

  /// <summary>The largest value of <see cref="FileSizeLimitMegabytes"/>.</summary>
  public const int MaxFileSizeLimitMegabytes = 100;

  /// <summary>The log of a new installation.</summary>
  public static LogSettings Default { get; } = new();

  /// <summary>Whether the program writes log files.</summary>
  public bool IsOn { get; init; } = true;

  /// <summary>The least important messages that are written.</summary>
  public LogSeverity Level { get; init; } = LogSeverity.Info;

  /// <summary>Older files are deleted.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is outside the limits.</exception>
  public int DaysToKeep
  {
    get;
    init => field = SettingRange.Check(value, MinDaysToKeep, MaxDaysToKeep);
  } = 14;

  /// <summary>The maximum size of one file.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is outside the limits.</exception>
  public int FileSizeLimitMegabytes
  {
    get;
    init => field = SettingRange.Check(value, MinFileSizeLimitMegabytes, MaxFileSizeLimitMegabytes);
  } = 10;
}
