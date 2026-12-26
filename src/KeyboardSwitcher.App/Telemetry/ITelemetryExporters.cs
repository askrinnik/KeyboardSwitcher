using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace KeyboardSwitcher.App.Telemetry;

/// <summary>The place where the telemetry goes. It must start no export after the deadline.</summary>
internal interface ITelemetryExporters
{
  public void AddTo(TracerProviderBuilder traces, ExportDeadline deadline);

  public void AddTo(MeterProviderBuilder metrics, ExportDeadline deadline);

  public void AddTo(LoggerProviderBuilder logs, ExportDeadline deadline);
}
