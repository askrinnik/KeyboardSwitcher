using System.Diagnostics;
using System.Text;
using KeyboardSwitcher.App.Logging;
using KeyboardSwitcher.App.Telemetry;
using KeyboardSwitcher.App.Tests.Logging;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Windows.Input;
using Microsoft.Extensions.Logging;
using Meter = System.Diagnostics.Metrics.Meter;

namespace KeyboardSwitcher.App.Tests.Telemetry;

/// <summary>
/// Proves that the search of the end-to-end tests can fail: leaks are planted into the text and into every kind of
/// telemetry on its way through the real exporter.
/// </summary>
[Collection(TelemetryGroup.Name)]
[Trait("Requirement", "TST-6")]
public sealed class TypedTextSearchTests
{
  private static readonly TypedTextSearch Search = new("ghbdtn", "привет");

  private readonly ManualClock _clock = new();

  [Theory]
  [InlineData("The word was ghbdtn")]
  [InlineData("GHBDTN")]
  [InlineData("the end of a word: bdtn.")]
  [InlineData("Привет")]
  [InlineData("""{ "word": "\u041f\u0440\u0438\u0432\u0435\u0442" }""")]
  [InlineData("""{ "word": "\u041F\u0440\u0438\u0432" }""")]
  public void Find_PlantedText_IsFound(string text)
  {
    Assert.NotEmpty(Search.Find(text));
    Assert.NotEmpty(Search.Find(Encoding.UTF8.GetBytes(text)));
    Assert.NotEmpty(Search.Find(Encoding.Unicode.GetBytes(text)));
    Assert.NotEmpty(Search.Find([0, .. Encoding.Unicode.GetBytes(text)]));
  }

  [Theory]
  [InlineData("")]
  [InlineData("[INF] Correction Automatic: Completed, English to Russian")]
  [InlineData("ghb dtn при вет")]
  public void Find_OtherText_FindsNothing(string text)
  {
    Assert.Empty(Search.Find(text));
    Assert.Empty(Search.Find(Encoding.UTF8.GetBytes(text)));
  }

  [Theory]
  [InlineData("nothing")]
  [InlineData("trace")]
  [InlineData("metric")]
  [InlineData("log entry")]
  public async Task Find_LeakInTheExport_IsFoundAndNothingElse(string place)
  {
    const string Leak = "Привет";
    await using var receiver = await TestReceiver.StartAsync();
    var export = new TelemetryExport(
      receiver.CreateSettings(), address => new OtlpExporters(address), TelemetryGroup.LongTime);

    Reports.SendAll(
      new TelemetryEvents(new ProgramLog(export.CreateLogger(""), _clock), () => export.Settings, _clock), _clock);
    using (var source = new ActivitySource(ProgramTraces.SourceName))
    using (var trace = source.StartActivity("planted"))
    {
      Assert.NotNull(trace);
      trace.SetTag("planted", place == "trace" ? Leak : "none");
    }

    using (var meter = new Meter(ProgramMetrics.MeterName))
    {
      meter.CreateCounter<long>("planted").Add(1, new KeyValuePair<string, object?>("planted", place == "metric" ? Leak : "none"));
      meter.CreateHistogram<double>("planted.histogram").Record(65, new KeyValuePair<string, object?>("key", 65));
      export.CreateLogger("").Log(LogLevel.Information, 0, place == "log entry" ? Leak : "-", null, (text, _) => text);
      export.Dispose();
    }

    await export.Work;
    var isFound = receiver.Requests.Any(request => Search.Find(request.Body).Length > 0);
    Assert.Equal(place != "nothing", isFound);

    // The other checks of the end-to-end tests see all three kinds too.
    var telemetry = new ReceivedTelemetry(receiver.Requests);
    Assert.Contains("correction.auto", telemetry.Spans);
    Assert.Contains("keyboardswitcher.corrections", telemetry.Metrics);
    Assert.Contains(telemetry.Entries, entry => entry.StartsWith("Correction ", StringComparison.Ordinal));
    Assert.Contains(("planted", place == "trace" ? Leak : "none"), telemetry.Attributes);
    Assert.Contains(("planted", place == "metric" ? Leak : "none"), telemetry.Attributes);
    Assert.Equal([("key", "65")], telemetry.PossibleKeys.Distinct());
    Assert.Contains(("Kind", nameof(CorrectionKind.Automatic)), telemetry.Attributes);
  }

  /// <summary>One digit is a normal duration, but with any other name it can be a key.</summary>
  [Fact]
  public async Task PossibleKeys_OneCharacterOrUnknownNumber_IsFoundButNotAShortDuration()
  {
    await using var receiver = await TestReceiver.StartAsync();
    var export = new TelemetryExport(
      receiver.CreateSettings(), address => new OtlpExporters(address), TelemetryGroup.LongTime);
    KeyValuePair<string, object?>[] attributes =
      [new("Milliseconds", 7), new("Count", 65), new("digit", 7), new("code", 65), new("letter", "g"), new("mark", ";")];
    export.CreateLogger("").Log(LogLevel.Information, 0, attributes, null, (_, _) => "planted");
    export.Dispose();
    await export.Work;

    var telemetry = new ReceivedTelemetry(receiver.Requests);
    Assert.Contains(("Milliseconds", "7"), telemetry.Attributes);
    Assert.Equal([("digit", "7"), ("code", "65"), ("letter", "g"), ("mark", ";")], telemetry.PossibleKeys);
  }

  [Fact]
  [Trait("Requirement", "NFR-1")]
  public async Task FindHistograms_ExportedDurations_HasTheirNumberBucketsAndMaximum()
  {
    await using var receiver = await TestReceiver.StartAsync();
    var export = new TelemetryExport(
      receiver.CreateSettings(), address => new OtlpExporters(address), TelemetryGroup.LongTime);
    using (var metrics = new InputMetricsProbe())
    {
      for (var i = 0; i < 98; i++)
      {
        metrics.Record(0.02);
      }

      metrics.Record(0.3);
      metrics.Record(7.25);
      export.Dispose();
    }

    await export.Work;
    var histogram = Assert.Single(new ReceivedTelemetry(receiver.Requests).FindHistograms(InputMetricsProbe.Name));
    Assert.Equal((100, 7.25, ""), (histogram.Count, histogram.Maximum, histogram.Tags));
    Assert.Equal(0.025, histogram.LimitOf(0.5));
    Assert.Equal(0.5, histogram.LimitOf(0.99));
    Assert.Equal(7.25, histogram.LimitOf(1));

    // At worst both slow values are among these ten, and the slowest of ten is their 99th percentile.
    Assert.Equal(7.25, histogram.LimitOf(0.99, 10));
    Assert.Equal(0.025, histogram.LimitOf(0.5, 10));
    Assert.Equal("up to 0.025 ms: 98, up to 0.5 ms: 1, up to 10 ms: 1", histogram.ToString());
  }

  /// <summary>Records into the metric of the keyboard hook, with the same buckets.</summary>
  private sealed class InputMetricsProbe : IDisposable
  {
    public const string Name = "keyboardswitcher.hook.duration";

    private readonly Meter _meter = new(InputThread.MeterName);
    private readonly System.Diagnostics.Metrics.Histogram<double> _durations;

    public InputMetricsProbe() => _durations = _meter.CreateHistogram(
      Name,
      unit: "ms",
      description: null,
      advice: new System.Diagnostics.Metrics.InstrumentAdvice<double> { HistogramBucketBoundaries = [0.01, 0.025, 0.5, 10] });

    public void Record(double milliseconds) => _durations.Record(milliseconds);

    public void Dispose() => _meter.Dispose();
  }
}
