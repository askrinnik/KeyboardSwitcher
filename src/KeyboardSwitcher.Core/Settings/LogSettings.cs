namespace KeyboardSwitcher.Core.Settings;

/// <summary>The log files (LOG-1 to LOG-4).</summary>
public sealed record LogSettings
{
  public const int MinDaysToKeep = 1;
  public const int MaxDaysToKeep = 365;
  public const int MinFileSizeLimitMegabytes = 1;
  public const int MaxFileSizeLimitMegabytes = 100;

  public static LogSettings Default { get; } = new();

  public bool IsOn { get; init; } = true;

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
