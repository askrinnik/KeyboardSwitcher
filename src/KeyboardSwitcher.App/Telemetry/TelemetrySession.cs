using KeyboardSwitcher.Windows.Input;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace KeyboardSwitcher.App.Telemetry;

/// <summary>
/// Collects and exports the telemetry from its creation until <see cref="End"/>. Before and after that there is no
/// listener, no thread and no connection.
/// </summary>
internal sealed class TelemetrySession
{
  private const string RuntimeMeterName = "System.Runtime";

  private readonly ExportDeadline _deadline = new();
  private readonly ITelemetryExporters _exporters;
  private readonly OpenTelemetrySdk _sdk;

  /// <summary>Starts the collection. The session disposes the exporters at its end.</summary>
  public TelemetrySession(ITelemetryExporters exporters)
  {
    _exporters = exporters;
    _sdk = OpenTelemetrySdk.Create(builder =>
    {
      // The SDK reads many OTEL_* variables from the environment of the user: addresses, headers, certificates, files
      // for unsent data. An empty configuration hides them all, so only this code decides.
      builder.Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
      builder
        .ConfigureResource(Describe)
        .WithTracing(traces => exporters.AddTo(
          traces.AddSource(ProgramTraces.SourceName).SetSampler(new AlwaysOnSampler()), _deadline))
        .WithMetrics(metrics => exporters.AddTo(
          metrics
            .AddMeter(ProgramMetrics.MeterName, InputThread.MeterName, RuntimeMeterName)
            .AddView(static instrument =>
              instrument.Meter.Name == RuntimeMeterName && !IsWanted(instrument.Name)
                ? MetricStreamConfiguration.Drop
                : null),
          _deadline))
        .WithLogging(logs => exporters.AddTo(logs, _deadline), static options => options.IncludeFormattedMessage = true);
    });
    Logger = _sdk.GetLoggerFactory().CreateLogger("KeyboardSwitcher");
  }

  /// <summary>The version of the program.</summary>
  public static string? ProgramVersion { get; } =
    typeof(TelemetrySession).Assembly.GetName().Version?.ToString();

  /// <summary>Exports log entries. It can still be called after the end and then does nothing.</summary>
  public ILogger Logger { get; }

  /// <summary>Makes sure that no export starts after a time, also if <see cref="End"/> is called later.</summary>
  public void StopSendingAt(long timestamp) => _deadline.Set(timestamp);

  /// <summary>
  /// Exports the rest and ends everything. At the deadline it cancels the requests that still run and drops the rest.
  /// </summary>
  public void End(long deadline)
  {
    _deadline.Set(deadline);

    // At the same time, because each one can need all of the time. If the computer is too busy for that, they run one
    // after another, so each one takes the time that is left. The disposal alone would wait up to 5 seconds for each.
    Parallel.Invoke(
      () => _sdk.TracerProvider.Shutdown(_deadline.RemainingMilliseconds),
      () => _sdk.MeterProvider.Shutdown(_deadline.RemainingMilliseconds),
      () => _sdk.LoggerProvider.Shutdown(_deadline.RemainingMilliseconds));
    _exporters.Dispose();
    _sdk.Dispose();
  }

  // The default of the SDK would add the values of OTEL_RESOURCE_ATTRIBUTES. The id of the instance is random.
  private static void Describe(ResourceBuilder resource) =>
    resource.Clear().AddTelemetrySdk().AddService("KeyboardSwitcher", serviceVersion: ProgramVersion);

  // The PRD wants memory, garbage collection and processor time.
  private static bool IsWanted(string name) =>
    name.StartsWith("dotnet.process.", StringComparison.Ordinal) || name.StartsWith("dotnet.gc.", StringComparison.Ordinal);
}
