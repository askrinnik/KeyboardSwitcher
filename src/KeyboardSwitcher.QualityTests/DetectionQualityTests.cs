using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.QualityTests;

/// <summary>
/// Compares the detection with the targets of the PRD (CI-4). The tuning sample is only for the choice of the options, so
/// its numbers are printed but not checked. Each language has to reach the targets alone, so that one cannot hide
/// the other.
/// </summary>
public class DetectionQualityTests(QualityFixture fixture, ITestOutputHelper output) : IClassFixture<QualityFixture>
{
  private const string FinalSample = "final";

  // Fewer words would make a rate of 0.1% a matter of luck.
  private const int MinWords = 20_000;

  private static QualityThresholds Thresholds => QualityThresholds.Load();

  [Theory]
  [InlineData("tuning")]
  [InlineData(FinalSample)]
  [Trait("Requirement", "CI-4")]
  public void Report_Sample_ShowsAllNumbers(string sample)
  {
    var report = fixture.CreateReport(sample);
    output.WriteLine(report);

    // The console of CI shows no output of passed tests, but the page of the run shows this file.
    if (Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY") is { Length: > 0 } summary)
    {
      File.AppendAllText(summary, $"```text\n{report}```\n\n");
    }

    Assert.All(QualityMetric.All, metric => Assert.Contains(metric.Name, report, StringComparison.Ordinal));
  }

  [Theory]
  [InlineData(Language.Russian)]
  [InlineData(Language.English)]
  [Trait("Requirement", "CI-4")]
  [Trait("Requirement", "AL-4")]
  public void FalseCorrections_FinalSample_ReachTheTarget(Language language)
  {
    var rate = QualityMetric.FalseCorrections.Measure(fixture[FinalSample, language]);

    Assert.True(rate.Total >= MinWords, $"Only {rate.Total} words were measured.");
    Assert.True(rate.Percent <= Thresholds.MaxFalseCorrectionsPercent, Describe(rate));
  }

  [Theory]
  [InlineData(Language.Russian)]
  [InlineData(Language.English)]
  [Trait("Requirement", "CI-4")]
  public void FixedLongWords_FinalSample_ReachTheTarget(Language language)
  {
    var rate = QualityMetric.LongWords.Measure(fixture[FinalSample, language]);

    Assert.True(rate.Percent >= Thresholds.MinFixedLongWordsPercent, Describe(rate));
  }

  [Theory]
  [InlineData(Language.Russian)]
  [InlineData(Language.English)]
  [Trait("Requirement", "CI-4")]
  [Trait("Requirement", "AL-3")]
  public void FixedShortWordsWithContext_FinalSample_ReachTheTarget(Language language)
  {
    var rate = QualityMetric.ShortWordsWithContext.Measure(fixture[FinalSample, language]);

    Assert.True(rate.Percent >= Thresholds.MinFixedShortWordsWithContextPercent, Describe(rate));
  }

  private string Describe(Rate rate) =>
    $"{rate.Count} of {rate.Total} words are not enough or too many for the target.{Environment.NewLine}{fixture.CreateReport(FinalSample)}";
}
