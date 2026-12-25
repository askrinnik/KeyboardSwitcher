namespace KeyboardSwitcher.Core.Settings;

/// <summary>The telemetry for the developer (TEL-1). It is off by default.</summary>
public sealed record TelemetrySettings
{
  public static TelemetrySettings Default { get; } = new();

  public bool IsOn { get; init; }

  public TelemetryAddress Address { get; init; } = TelemetryAddress.Default;

  /// <summary>Whether traces may have the names of processes (TEL-4).</summary>
  public bool AreProcessNamesAllowed { get; init; }
}
