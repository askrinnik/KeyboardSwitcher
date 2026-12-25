using System.Globalization;
using System.Text;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Tests.Layouts;

namespace KeyboardSwitcher.QualityTests;

/// <summary>
/// Measures the time of one decision with the real data files. NFR-1 limits the whole handling of a key: the hook, the
/// buffer and this decision. So this is only a part of it.
/// </summary>
[Collection(nameof(LatencyTests))]
public class LatencyTests(ShippedCore core, ITestOutputHelper output)
{
  // NFR-1 gives 25 ms to the whole event. A decision takes some microseconds, so 1 ms leaves the time to the other
  // parts and also survives a slow and busy CI machine.
  private static readonly TimeSpan Limit = TimeSpan.FromMilliseconds(1);

  // With fewer decisions the 99th percentile would depend on a few of them.
  private const int MinDecisions = 100_000;

  // Enough calls for the runtime to compile the hot code a second time.
  private const int WarmUpSentences = 1000;

  [Fact]
  [Trait("Requirement", "NFR-1")]
  [Trait("Requirement", "TST-3")]
  public void Decide_AllWordsOfTheFinalSample_TakesFarLessThanAKeyEventMayTake()
  {
    var recorder = new LatencyRecorder(core.Decide);
    var simulator = new TypingSimulator(StandardLayouts.Both, recorder.Decide, ApplicationMode.Normal);
    TypeFinalSample(simulator, WarmUpSentences);
    recorder.Clear();
    TypeFinalSample(simulator, int.MaxValue);

    var endOfWord = recorder.Summarize(WordMoment.EndOfWord);
    var insideWord = recorder.Summarize(WordMoment.InsideWord);
    var report = CreateReport(endOfWord, insideWord, core.Start);
    ReportWriter.Write(output, report);

    Assert.All([endOfWord, insideWord], latency =>
    {
      Assert.True(latency.Count >= MinDecisions, report);
      Assert.True(latency.Percentile99 < Limit, report);
    });
  }

  [Fact]
  [Trait("Requirement", "TST-3")]
  public void Of_KnownTimes_GivesTheirPercentiles()
  {
    var latency = Latency.Of(Enumerable.Range(1, 200).Reverse().Select(number => TimeSpan.FromMicroseconds(number)));

    Assert.Equal(
      new Latency(200, TimeSpan.FromMicroseconds(100), TimeSpan.FromMicroseconds(198), TimeSpan.FromMicroseconds(200)),
      latency);
  }

  private static void TypeFinalSample(TypingSimulator simulator, int maxSentences)
  {
    foreach (var language in Enum.GetValues<Language>())
    {
      QualityMeasurement.Run(TestData.ReadSentences("final", language).Take(maxSentences), language, simulator);
    }
  }

  private static string CreateReport(Latency endOfWord, Latency insideWord, CoreStart start)
  {
    var first = start.FirstDecisions;
    var report = new StringBuilder();
    report.AppendLine("Time of one decision, without the keyboard hook");
    report.AppendLine(CultureInfo.InvariantCulture, $"End of a word:    {endOfWord}");
    report.AppendLine(CultureInfo.InvariantCulture, $"Inside a word:    {insideWord}");
    report.AppendLine(CultureInfo.InvariantCulture, $"After the start:  first {Milliseconds(first[0])}, last of the first word {Milliseconds(first[^1])}, slowest {Milliseconds(first.Max())}");
    report.AppendLine(CultureInfo.InvariantCulture, $"Load of all data: {Milliseconds(start.Load)}");
    report.AppendLine(CultureInfo.InvariantCulture, $"Managed memory:   {Megabytes(start.ManagedBytes)}");
    report.AppendLine(CultureInfo.InvariantCulture, $"Working set:      {Megabytes(start.WorkingSetBytes)} of the test process, {Megabytes(start.WorkingSetGrowthBytes)} of it from the load");

    return report.ToString();
  }

  private static string Milliseconds(TimeSpan time) =>
    string.Create(CultureInfo.InvariantCulture, $"{time.TotalMilliseconds:F2} ms");

  private static string Megabytes(long bytes) =>
    string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024.0 / 1024.0:F1} MB");
}

/// <summary>Other tests of the project would take processor time from the measurement.</summary>
[CollectionDefinition(nameof(LatencyTests), DisableParallelization = true)]
public sealed class LatencyTestGroup;
