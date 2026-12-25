using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.QualityTests;

/// <summary>
/// Compares the decisions of the core with the targets of the PRD (CI-4), in both modes that correct automatically. The tuning sample is only for the choice of the options, so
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
    ReportWriter.Write(output, report);

    Assert.All(QualityMetric.All, metric => Assert.Contains(metric.Name, report, StringComparison.Ordinal));
  }

  [Theory]
  [InlineData(Language.Russian, ApplicationMode.Normal)]
  [InlineData(Language.Russian, ApplicationMode.Careful)]
  [InlineData(Language.English, ApplicationMode.Normal)]
  [InlineData(Language.English, ApplicationMode.Careful)]
  [Trait("Requirement", "CI-4")]
  [Trait("Requirement", "AL-4")]
  public void FalseCorrections_FinalSample_ReachTheTarget(Language language, ApplicationMode mode)
  {
    var rate = QualityMetric.FalseCorrections.Measure(fixture[FinalSample, language][mode]);

    Assert.True(rate.Total >= MinWords, $"Only {rate.Total} words were measured.");
    Assert.True(rate.Percent <= Thresholds.MaxFalseCorrectionsPercent, Describe(rate));
  }

  [Theory]
  [InlineData(Language.Russian, ApplicationMode.Normal)]
  [InlineData(Language.Russian, ApplicationMode.Careful)]
  [InlineData(Language.English, ApplicationMode.Normal)]
  [InlineData(Language.English, ApplicationMode.Careful)]
  [Trait("Requirement", "CI-4")]
  public void FixedLongWords_FinalSample_ReachTheTarget(Language language, ApplicationMode mode)
  {
    var rate = QualityMetric.LongWords.Measure(fixture[FinalSample, language][mode]);

    Assert.True(rate.Percent >= Thresholds.MinFixedLongWordsPercent, Describe(rate));
  }

  [Theory]
  [InlineData(Language.Russian, ApplicationMode.Normal)]
  [InlineData(Language.Russian, ApplicationMode.Careful)]
  [InlineData(Language.English, ApplicationMode.Normal)]
  [InlineData(Language.English, ApplicationMode.Careful)]
  [Trait("Requirement", "CI-4")]
  [Trait("Requirement", "AL-3")]
  public void FixedShortWordsWithContext_FinalSample_ReachTheTarget(Language language, ApplicationMode mode)
  {
    var rate = QualityMetric.ShortWordsWithContext.Measure(fixture[FinalSample, language][mode]);

    Assert.True(rate.Percent >= Thresholds.MinFixedShortWordsWithContextPercent, Describe(rate));
  }

  private string Describe(Rate rate) =>
    $"{rate.Count} of {rate.Total} words are not enough or too many for the target.{Environment.NewLine}{fixture.CreateReport(FinalSample)}";
}
