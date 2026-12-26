namespace KeyboardSwitcher.App.Tests.Telemetry;

/// <summary>Metrics and traces are global in the process, so only one test at a time may listen to them.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TelemetryGroup
{
  public const string Name = "Telemetry";

  /// <summary>A shutdown time that also a very busy computer does not need. The tests never wait for its end.</summary>
  public static readonly TimeSpan LongTime = TimeSpan.FromMinutes(2);
}
