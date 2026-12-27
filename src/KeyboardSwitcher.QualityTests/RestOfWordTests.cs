using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.QualityTests;

/// <summary>
/// Measures how often the end of a correct word is changed after the deletion of unknown text (FR-60). The PRD has no
/// target for it.
/// </summary>
public class RestOfWordTests(ShippedCore core, ITestOutputHelper output)
{
  // Fewer words would make each wrong change a large part of the rate.
  private const int MinWords = 10_000;

  // The limit of the option MinPartLetters.
  private const int MinLetters = 5;
  private const double MaxChangedPercent = 0.02;

  [Theory]
  [InlineData("tuning")]
  [InlineData("final")]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "TST-3")]
  public void Report_RestOfWord_ShowsBothLanguages(string part)
  {
    var columns = new[]
    {
      ("Russian", Run(part, Language.Russian)),
      ("English", Run(part, Language.English)),
    };
    var report = RestOfWordMeasurement.CreateReport(part, columns);
    ReportWriter.Write(output, report);

    Assert.All(columns, column => Assert.Contains(column.Item1, report, StringComparison.Ordinal));
  }

  // Measured on 2026-12-27: 0.005% and 0.010%, 2 and 3 of the ends. The limit allows 8 and 6.
  [Theory]
  [InlineData(Language.Russian)]
  [InlineData(Language.English)]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "AL-4")]
  [Trait("Requirement", "CI-4")]
  public void ChangedRestsOfWords_FinalSample_StayBelowTheLimit(Language language)
  {
    var outcomes = Run("final", language);
    var rate = RestOfWordMeasurement.Changed(outcomes, MinLetters);

    Assert.True(rate.Total >= MinWords, $"Only {rate.Total} ends of words were measured.");
    Assert.True(rate.Percent <= MaxChangedPercent, $"{rate.Count} of {rate.Total} ends of words were changed.");
    Assert.Equal(0, RestOfWordMeasurement.Changed(outcomes, 0, MinLetters - 1).Count);
  }

  private List<WordOutcome> Run(string part, Language language) =>
    RestOfWordMeasurement.Run(
      TestData.ReadSentences(part, language), language, core.CreateSimulator(ApplicationMode.Normal));
}
