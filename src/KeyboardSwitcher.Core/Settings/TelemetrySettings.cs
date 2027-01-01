namespace KeyboardSwitcher.Core.Settings;

/// <summary>The telemetry for the developer (TEL-1). It is off by default.</summary>
public sealed record TelemetrySettings
{
  /// <summary>The telemetry of a new installation: off.</summary>
  public static TelemetrySettings Default { get; } = new();

  /// <summary>Whether the program sends telemetry.</summary>
  public bool IsOn { get; init; }

  /// <summary>The receiver on this computer that gets the telemetry.</summary>
  public TelemetryAddress Address { get; init; } = TelemetryAddress.Default;

  /// <summary>Whether traces may have the names of processes (TEL-4).</summary>
  public bool AreProcessNamesAllowed { get; init; }
}
