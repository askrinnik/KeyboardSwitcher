using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.QualityTests;

/// <summary>
/// Measures commands, paths, code and other technical text (FR-17). The PRD has no target for it, and the clean
/// sentences of the other tests hide its errors.
/// </summary>
public class TechnicalTextTests(QualityFixture fixture, ITestOutputHelper output) : IClassFixture<QualityFixture>
{
  // Fewer words would make each error a large part of the rate.
  private const int MinWords = 500;

  [Theory]
  [InlineData("tuning")]
  [InlineData("final")]
  [Trait("Requirement", "FR-17")]
  [Trait("Requirement", "TST-3")]
  public void Report_TechnicalText_ShowsAllKinds(string part)
  {
    var measurements = fixture.GetTechnicalText(part);
    var report = QualityReport.CreateTechnical(part, measurements);
    ReportWriter.Write(output, report);

    Assert.All(measurements.Keys, kind => Assert.Contains(kind, report, StringComparison.Ordinal));
  }

  // Measured on 2026-12-26: 0.48% (4 words) and 0.24% (2 words). The limits leave room for as many again.
  [Theory]
  [InlineData(ApplicationMode.Normal, 1.0)]
  [InlineData(ApplicationMode.Careful, 0.5)]
  [Trait("Requirement", "FR-17")]
  [Trait("Requirement", "CI-4")]
  public void FalseCorrections_FinalTechnicalText_StayBelowTheLimit(ApplicationMode mode, double maxPercent)
  {
    var rate = Sum(QualityMetric.FalseCorrections, mode);

    Assert.True(rate.Total >= MinWords, $"Only {rate.Total} words were measured.");
    Assert.True(rate.Percent <= maxPercent, Describe(rate));
  }

  // Measured on 2026-12-26: 81% and 80%. Two thirds of the rest are single letters and words with digits, which
  // stay by design.
  [Theory]
  [InlineData(ApplicationMode.Normal, 75)]
  [InlineData(ApplicationMode.Careful, 75)]
  [Trait("Requirement", "FR-17")]
  [Trait("Requirement", "CI-4")]
  public void FixedWords_FinalTechnicalText_StayAboveTheLimit(ApplicationMode mode, double minPercent)
  {
    var rate = Sum(QualityMetric.AllWords, mode);

    Assert.True(rate.Percent >= minPercent, Describe(rate));
  }

  private Rate Sum(QualityMetric metric, ApplicationMode mode) =>
    fixture.GetTechnicalText("final").Values.Aggregate(default(Rate), (sum, sample) => sum + metric.Measure(sample[mode]));

  private string Describe(Rate rate) =>
    $"{rate.Count} of {rate.Total} words.{Environment.NewLine}{QualityReport.CreateTechnical("final", fixture.GetTechnicalText("final"))}";
}
