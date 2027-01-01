using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Telemetry;

/// <summary>
/// Turns the events of the engine into metrics and traces and passes them on. Without telemetry nobody listens, and it
/// creates no objects.
/// </summary>
/// <remarks>
/// The log has to be behind it and not beside it: while a correction is passed on, its trace is the current one, and the
/// entries of the log get its id (TEL-5).
/// </remarks>
/// <param name="next">Gets every event, for example the log.</param>
/// <param name="getSettings">Returns the settings that apply now, see <see cref="TelemetryExport.Settings"/>.</param>
/// <param name="time">The clock of the engine.</param>
public sealed class TelemetryEvents(ICorrectionEvents next, Func<TelemetrySettings> getSettings, TimeProvider time)
  : ICorrectionEvents
{
  /// <inheritdoc />
  public void OnDecision(DecisionReport report)
  {
    ProgramMetrics.Count(report);
    next.OnDecision(report);
  }

  /// <inheritdoc />
  public void OnCorrection(CorrectionReport report)
  {
    ProgramMetrics.Count(report);
    using var trace = ProgramTraces.Trace(
      report, time, getSettings().AreProcessNamesAllowed ? report.ProcessName : null);
    next.OnCorrection(report);
  }

  /// <inheritdoc />
  public void OnBufferReset(BufferResetReason reason)
  {
    ProgramMetrics.Count(reason);
    next.OnBufferReset(reason);
  }

  /// <inheritdoc />
  public void OnObstaclesChanged(AutoCorrectionObstacles obstacles) => next.OnObstaclesChanged(obstacles);
}
