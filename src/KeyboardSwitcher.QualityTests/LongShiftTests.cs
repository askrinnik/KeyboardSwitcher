using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.QualityTests;

/// <summary>
/// Measures how many words are repaired after a long Shift (FR-21). The PRD has no target for it: an unknown name stays
/// on purpose, because a type such as <c>IEnumerable</c> has the same shape.
/// </summary>
public class LongShiftTests(ShippedCore core, ITestOutputHelper output)
{
  // Fewer words would make each name a large part of the rate.
  private const int MinWords = 1000;
  private const double MinRepairedPercent = 90;

  [Theory]
  [InlineData("tuning")]
  [InlineData("final")]
  [Trait("Requirement", "FR-21")]
  [Trait("Requirement", "TST-3")]
  public void Report_LongShift_ShowsAllTexts(string part)
  {
    var texts = new[]
    {
      ("Russian", Run(TestData.ReadSentences(part, Language.Russian), Language.Russian)),
      ("English", Run(TestData.ReadSentences(part, Language.English), Language.English)),
      ("Technical", Run(TestData.ReadTechnicalText(part).SelectMany(lines => lines), Language.English)),
    };
    var report = LongShiftMeasurement.CreateReport(part, texts);
    ReportWriter.Write(output, report);

    Assert.All(texts, text => Assert.Contains(text.Item1, report, StringComparison.Ordinal));
  }

  // Measured on 2026-12-26: 97.4% and 94.6%. Most of the rest are names that the word list does not have.
  [Theory]
  [InlineData(Language.Russian)]
  [InlineData(Language.English)]
  [Trait("Requirement", "FR-21")]
  [Trait("Requirement", "CI-4")]
  public void RepairedLongWords_FinalSample_StayAboveTheLimit(Language language)
  {
    var rate = LongShiftMeasurement.RepairedLongWords(Run(TestData.ReadSentences("final", language), language));

    Assert.True(rate.Total >= MinWords, $"Only {rate.Total} words were measured.");
    Assert.True(rate.Percent >= MinRepairedPercent, $"{rate.Count} of {rate.Total} words were repaired.");
  }

  private List<LongShiftOutcome> Run(IEnumerable<string> sentences, Language language) =>
    LongShiftMeasurement.Run(sentences, language, core.CreateSimulator(ApplicationMode.Normal));
}
