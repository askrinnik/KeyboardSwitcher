using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace KeyboardSwitcher.App.Telemetry;

/// <summary>
/// The place where the telemetry goes. It must start no export after the deadline. The session that uses it disposes it.
/// </summary>
internal interface ITelemetryExporters : IDisposable
{
  public void AddTo(TracerProviderBuilder traces, ExportDeadline deadline);

  public void AddTo(MeterProviderBuilder metrics, ExportDeadline deadline);

  public void AddTo(LoggerProviderBuilder logs, ExportDeadline deadline);
}
