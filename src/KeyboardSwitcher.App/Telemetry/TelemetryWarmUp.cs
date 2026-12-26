using System.Diagnostics;
using KeyboardSwitcher.App.Logging;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace KeyboardSwitcher.App.Telemetry;

/// <summary>
/// Compiles the way of the events through the SDK. Otherwise the first correction would do it on the input thread and
/// hold the keys for more than 100 ms (NFR-1).
/// </summary>
internal static class TelemetryWarmUp
{
  /// <summary>Sends events to a session that exports nothing. No other session may exist meanwhile.</summary>
  public static void Run()
  {
    var time = TimeProvider.System;
    var session = new TelemetrySession(new NoExporters());
    var events = new TelemetryEvents(new ProgramLog(session.Logger, time), () => TelemetrySettings.Default, time);
    events.OnDecision(new(WordMoment.EndOfWord, SkipReason.Rule, ApplicationMode.Normal, TimeSpan.Zero));
    events.OnBufferReset(BufferResetReason.OtherKey);
    var now = time.GetTimestamp();
    var report = new CorrectionReport(
      CorrectionKind.Automatic,
      InputOutcome.LayoutNotChanged,
      From: null,
      To: null,
      CorrectionReason.Algorithm,
      WordMoment.EndOfWord,
      ApplicationMode.Normal,
      TimeSpan.Zero)
    {
      Steps = [new(CorrectionOperation.Detection, now, now)],
    };
    events.OnCorrection(report);
    events.OnCorrection(report with { Kind = CorrectionKind.Manual, Reason = null, Moment = null });
    session.End(ExportDeadline.After(TelemetryExport.ShutdownTime));
  }

  private sealed class NoExporters : ITelemetryExporters
  {
    public void AddTo(TracerProviderBuilder traces, ExportDeadline deadline) =>
      traces.AddProcessor(new BatchActivityExportProcessor(new NoExporter<Activity>()));

    public void AddTo(MeterProviderBuilder metrics, ExportDeadline deadline) =>
      metrics.AddReader(new BaseExportingMetricReader(new NoExporter<Metric>()));

    public void AddTo(LoggerProviderBuilder logs, ExportDeadline deadline) =>
      logs.AddProcessor(new BatchLogRecordExportProcessor(new NoExporter<LogRecord>()));

    public void Dispose()
    {
      // There is no connection.
    }
  }

  private sealed class NoExporter<T> : BaseExporter<T>
    where T : class
  {
    public override ExportResult Export(in Batch<T> batch) => ExportResult.Success;
  }
}
