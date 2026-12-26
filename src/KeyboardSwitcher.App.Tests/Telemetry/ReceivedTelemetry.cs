using System.Globalization;

namespace KeyboardSwitcher.App.Tests.Telemetry;

/// <summary>What a receiver got, decoded as far as the tests need it.</summary>
/// <remarks>
/// The numbers are the fields of the messages in the definition of OTLP, version 1:
/// <code>
/// request --1--> resource --2--> scope --2--> span, metric or log entry
///                    +--1--> attributes
/// </code>
/// </remarks>
internal sealed class ReceivedTelemetry(IEnumerable<ReceivedRequest> requests)
{
  // The numbers in the log entries: durations and how often something happened.
  private static readonly string[] AllowedNumbers = ["Milliseconds", "Count", "Hidden"];

  private readonly ReceivedRequest[] _requests = [.. requests];

  /// <summary>The names of the finished parts of all traces.</summary>
  public string[] Spans => [.. Items("TraceService").Select(span => span.Text(5))];

  /// <summary>The texts of the log entries.</summary>
  public string[] Entries => [.. Items("LogsService").Select(entry => entry.Find(5).Single().Text(1))];

  /// <summary>The names of all metrics.</summary>
  public string[] Metrics => [.. Items("MetricsService").Select(metric => metric.Text(1)).Distinct()];

  /// <summary>Returns every attribute of every span, measurement and log entry with its value.</summary>
  public (string Name, string Value)[] Attributes
  {
    get
    {
      var spans = Items("TraceService").SelectMany(span => span.Find(9));
      var entries = Items("LogsService").SelectMany(entry => entry.Find(6));
      var counters = Items("MetricsService").SelectMany(metric => metric.Find(5, 1).Concat(metric.Find(7, 1)));
      var histograms = Items("MetricsService").SelectMany(metric => metric.Find(9, 1));
      return
      [
        .. spans
          .Concat(entries)
          .Concat(counters.SelectMany(point => point.Find(7)))
          .Concat(histograms.SelectMany(point => point.Find(9)))
          .Select(ReadAttribute),
      ];
    }
  }

  /// <summary>Returns the attributes that can be a single key: a number with an unknown meaning or one character.</summary>
  /// <remarks>A short duration is one character too, so for digits only the name tells the meaning.</remarks>
  public (string Name, string Value)[] PossibleKeys =>
  [
    .. Attributes.Where(attribute =>
      long.TryParse(attribute.Value, out _)
        ? !AllowedNumbers.Contains(attribute.Name)
        : attribute.Value.Length == 1),
  ];

  /// <summary>Returns the last state of a histogram. Every export has the values since the start of the program.</summary>
  public ReceivedHistogram[] FindHistograms(string name) =>
  [
    .. Items("MetricsService")
      .Where(metric => metric.Text(1) == name)
      .SelectMany(metric => metric.Find(9, 1))
      .Select(point => new ReceivedHistogram(
        name,
        string.Join(", ", point.Find(9).Select(ReadAttribute).Select(tag => $"{tag.Name}={tag.Value}")),
        point.Number(4),
        point.Double(12),
        point.List<double>(7),
        point.List<long>(6)))
      .GroupBy(histogram => histogram.Tags)
      .Select(series => series.MaxBy(histogram => histogram.Count)!),
  ];

  private static (string Name, string Value) ReadAttribute(ProtobufMessage attribute)
  {
    var value = attribute.Find(2).Single();
    return (
      attribute.Text(1),
      value.Has(1) ? value.Text(1)
      : value.Has(3) ? value.Number(3).ToString(CultureInfo.InvariantCulture)
      : value.Has(2) ? "bool"
      : "other type");
  }

  private IEnumerable<ProtobufMessage> Items(string service) => _requests
    .Where(request => request.Path.Contains(service, StringComparison.Ordinal))
    .SelectMany(request => request.Decode().Find(1, 2, 2));
}
