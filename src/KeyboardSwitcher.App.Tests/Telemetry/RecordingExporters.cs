using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using KeyboardSwitcher.App.Telemetry;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace KeyboardSwitcher.App.Tests.Telemetry;

/// <summary>Keeps the telemetry in memory. The metrics are exported once, at the end.</summary>
internal sealed class RecordingExporters : ITelemetryExporters
{
  public ConcurrentQueue<RecordedSpan> Spans { get; } = [];

  public ConcurrentQueue<RecordedMetric> Metrics { get; } = [];

  public ConcurrentQueue<RecordedEntry> Entries { get; } = [];

  public ConcurrentDictionary<string, object> Resource { get; } = [];

  public void AddTo(TracerProviderBuilder traces, ExportDeadline deadline) =>
    traces.AddProcessor(new SimpleActivityExportProcessor(new Exporter<Activity>(this, Record)));

  public void AddTo(MeterProviderBuilder metrics, ExportDeadline deadline) =>
    metrics.AddReader(new BaseExportingMetricReader(new Exporter<Metric>(this, Record)));

  public void AddTo(LoggerProviderBuilder logs, ExportDeadline deadline) =>
    logs.AddProcessor(new SimpleLogRecordExportProcessor(new Exporter<LogRecord>(this, Record)));

  public void Dispose()
  {
    // The tests read the telemetry after the end.
  }

  private static string Join(IEnumerable<KeyValuePair<string, object?>> tags) => string.Join(
    ", ", tags.Select(tag => $"{tag.Key.Replace("keyboardswitcher.", "", StringComparison.Ordinal)}={tag.Value}"));

  private void Record(Activity activity) => Spans.Enqueue(new(
    activity.OperationName,
    activity.SpanId.ToString(),
    activity.ParentSpanId.ToString(),
    activity.TraceId.ToString(),
    Join(activity.TagObjects),
    activity.Status == ActivityStatusCode.Error,
    activity.StartTimeUtc,
    activity.Duration));

  private void Record(Metric metric)
  {
    foreach (ref readonly var point in metric.GetMetricPoints())
    {
      var tags = new List<KeyValuePair<string, object?>>();
      foreach (var tag in point.Tags)
      {
        tags.Add(tag);
      }

      Metrics.Enqueue(new(metric.Name, metric.MetricType.ToString(), metric.Unit, Join(tags), ReadValue(metric, point)));
    }
  }

  private void Record(LogRecord entry) =>
    Entries.Enqueue(new(entry.FormattedMessage ?? "", entry.TraceId.ToString(), entry.Exception is not null));

  private static long ReadValue(Metric metric, in MetricPoint point) => metric.MetricType switch
  {
    MetricType.Histogram => point.GetHistogramCount(),
    MetricType.LongSum => point.GetSumLong(),
    _ => 0,
  };

  private sealed class Exporter<T>(RecordingExporters owner, Action<T> record) : BaseExporter<T>
    where T : class
  {
    public override ExportResult Export(in Batch<T> batch)
    {
      foreach (var (key, value) in ParentProvider.GetResource().Attributes)
      {
        owner.Resource[key] = Convert.ToString(value, CultureInfo.InvariantCulture)!;
      }

      foreach (var item in batch)
      {
        record(item);
      }

      return ExportResult.Success;
    }
  }
}
