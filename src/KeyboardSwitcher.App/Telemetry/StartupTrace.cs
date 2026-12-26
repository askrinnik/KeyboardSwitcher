namespace KeyboardSwitcher.App.Telemetry;

/// <summary>
/// Measures the start of the program. The settings are a part of it, and only they tell whether telemetry is on, so the
/// trace is created at the end from the measured times. One thread uses it.
/// </summary>
public sealed class StartupTrace(TimeProvider time)
{
  private readonly long _startedAt = time.GetTimestamp();
  private readonly List<StartupStep> _steps = [];

  /// <summary>Runs a part of the start and measures it, also if it fails.</summary>
  public T Measure<T>(StartupOperation operation, Func<T> work)
  {
    ArgumentNullException.ThrowIfNull(work);

    var start = time.GetTimestamp();
    try
    {
      return work();
    }
    finally
    {
      _steps.Add(new(operation, start, time.GetTimestamp()));
    }
  }

  /// <inheritdoc cref="Measure{T}"/>
  public void Measure(StartupOperation operation, Action work)
  {
    ArgumentNullException.ThrowIfNull(work);

    Measure(operation, () =>
    {
      work();
      return true;
    });
  }

  /// <summary>Creates the trace. <see cref="TelemetryExport"/> must exist already if telemetry is on.</summary>
  /// <param name="log">Writes the log entries that belong to the trace (TEL-5).</param>
  public void Complete(Action log)
  {
    ArgumentNullException.ThrowIfNull(log);

    using var trace = ProgramTraces.TraceStartup(
      _steps, _startedAt, time, TelemetrySession.ProgramVersion, DeliveryInformation.Current);
    log();
  }
}
