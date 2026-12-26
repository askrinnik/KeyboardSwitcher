using System.Diagnostics;
using KeyboardSwitcher.Core.Settings;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace KeyboardSwitcher.App.Telemetry;

/// <summary>
/// Sends the telemetry to a receiver on this computer with OTLP over gRPC. What the receiver does not take in time is
/// dropped: the queues of the SDK are bounded, and there is no second attempt (TEL-2).
/// </summary>
/// <remarks>
/// <see cref="LoopbackConnections"/> makes sure that nothing leaves this computer (SEC-1). The exporters below start no
/// request after the deadline, and <see cref="Dispose"/> ends the requests that still run.
/// </remarks>
internal sealed class OtlpExporters : ITelemetryExporters
{
  /// <summary>The time for one request. A receiver on the same computer needs milliseconds.</summary>
  internal const int TimeoutMilliseconds = 5000;

  // The limit of the SDK is 64 MB. Full queues need far less.
  private const int MaxRequestBytes = 4 * 1024 * 1024;

  // A short interval would tell when the user types (TEL-3).
  private const int MetricIntervalMilliseconds = 60_000;

  private readonly Uri _endpoint;
  private readonly LoopbackConnections _connections = new();

  public OtlpExporters(TelemetryAddress address)
  {
    _endpoint = address.Uri;
    ProcessVariables.Prepare();
  }

  public void AddTo(TracerProviderBuilder traces, ExportDeadline deadline) =>
    traces.AddProcessor(new BatchActivityExportProcessor(new TraceExporter(CreateOptions(), deadline)));

  public void AddTo(MeterProviderBuilder metrics, ExportDeadline deadline) =>
    metrics.AddReader(new PeriodicExportingMetricReader(
      new MetricExporter(CreateOptions(), deadline), MetricIntervalMilliseconds, TimeoutMilliseconds));

  public void AddTo(LoggerProviderBuilder logs, ExportDeadline deadline)
  {
    var exporter = new OtlpLogExporter(CreateOptions());
    logs
      .AddProcessor(new ProviderLink(exporter))
      .AddProcessor(new BatchLogRecordExportProcessor(new LogExporter(exporter, deadline)));
  }

  /// <summary>Closes the connections. The SDK would leave them open.</summary>
  public void Dispose() => _connections.Dispose();

  private OtlpExporterOptions CreateOptions()
  {
    var options = new OtlpExporterOptions
    {
      Endpoint = _endpoint,
      Protocol = OtlpExportProtocol.Grpc,
      TimeoutMilliseconds = TimeoutMilliseconds,
      MaxRequestSizeBytes = MaxRequestBytes,
    };
    _connections.Use(options);
    return options;
  }

  // The threads of the SDK go on with a full queue after the shutdown gave up waiting for them.
  private sealed class TraceExporter(OtlpExporterOptions options, ExportDeadline deadline) : OtlpTraceExporter(options)
  {
    public override ExportResult Export(in Batch<Activity> activityBatch) =>
      deadline.HasPassed ? ExportResult.Failure : base.Export(activityBatch);
  }

  private sealed class MetricExporter(OtlpExporterOptions options, ExportDeadline deadline) : OtlpMetricExporter(options)
  {
    public override ExportResult Export(in Batch<Metric> metrics) =>
      deadline.HasPassed ? ExportResult.Failure : base.Export(metrics);
  }

  // The class of the package is sealed, so this one passes everything on.
  private sealed class LogExporter(OtlpLogExporter exporter, ExportDeadline deadline) : BaseExporter<LogRecord>
  {
    public override ExportResult Export(in Batch<LogRecord> batch) =>
      deadline.HasPassed ? ExportResult.Failure : exporter.Export(batch);

    protected override bool OnShutdown(int timeoutMilliseconds) => exporter.Shutdown(timeoutMilliseconds);
  }

  /// <summary>
  /// Exports nothing. The SDK tells an exporter its provider, and so the name of the service, only through a processor.
  /// </summary>
  private sealed class ProviderLink(OtlpLogExporter exporter) : SimpleLogRecordExportProcessor(exporter)
  {
    public override void OnEnd(LogRecord data)
    {
      // The other processor exports the entry.
    }

    // Too early: the other processor still has entries.
    protected override bool OnShutdown(int timeoutMilliseconds) => true;
  }
}
