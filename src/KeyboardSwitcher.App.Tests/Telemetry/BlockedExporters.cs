using System.Diagnostics;
using KeyboardSwitcher.App.Telemetry;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace KeyboardSwitcher.App.Tests.Telemetry;

/// <summary>Queues like the real ones, but every export hangs until <see cref="Release"/>.</summary>
internal sealed class BlockedExporters : ITelemetryExporters
{
  private readonly TaskCompletionSource _released = new();
  private int _started;
  private int _finished;

  public int Started => Volatile.Read(ref _started);

  public int Finished => Volatile.Read(ref _finished);

  public void AddTo(TracerProviderBuilder traces, ExportDeadline deadline) =>
    traces.AddProcessor(new BatchActivityExportProcessor(new Exporter<Activity>(this)));

  public void AddTo(MeterProviderBuilder metrics, ExportDeadline deadline) =>
    metrics.AddReader(new PeriodicExportingMetricReader(new Exporter<Metric>(this)));

  public void AddTo(LoggerProviderBuilder logs, ExportDeadline deadline) =>
    logs.AddProcessor(new BatchLogRecordExportProcessor(new Exporter<LogRecord>(this)));

  /// <summary>Does not release the exports: the end of the session must not depend on them.</summary>
  public void Dispose()
  {
  }

  public void Release() => _released.TrySetResult();

  private sealed class Exporter<T>(BlockedExporters owner) : BaseExporter<T>
    where T : class
  {
    public override ExportResult Export(in Batch<T> batch)
    {
      Interlocked.Increment(ref owner._started);
      owner._released.Task.Wait();
      Interlocked.Increment(ref owner._finished);
      return ExportResult.Success;
    }
  }
}
