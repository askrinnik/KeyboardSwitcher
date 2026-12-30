using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Tests.Detection;

public class DetectionOptionsTests
{
  private static readonly DetectionOptions Default = DetectionOptions.Default;

  public static TheoryData<DetectionOptions> InvalidOptions =>
  [
    Default with { EndOfWordThreshold = -1 },
    Default with { EndOfWordThreshold = double.NaN },
    Default with { InsideWordThreshold = 3 },
    Default with { UnknownWordThreshold = 3 },
    Default with { CarefulThreshold = 3 },
    Default with { CarefulThreshold = double.PositiveInfinity },
    Default with { MinInsideWordLetters = 2 },
    Default with { MinPartLetters = 2 },
    Default with { PhraseStartMinimum = 2 },
    Default with { PhraseStartMinimum = double.PositiveInfinity },
    Default with { ContextBonus = -1 },
    Default with { UnknownWordMaximum = double.NaN },
    Default with { UnknownWordMaximum = 3.5 },
    Default with { KnownWordMinimum = double.NaN },
    Default with { TechnicalTermMinimum = 2 },
    Default with { MaxAbbreviationLetters = -1 },
    Default with { AbbreviationRivalMinimum = 7.1 },
    Default with { AbbreviationRivalMinimum = double.NaN },
    Default with { TypicalLetterLogProbability = 1 },
    Default with { UsualMarkPenalty = -1 },
    Default with { UnusualMarkPenalty = 0 },
    Default with { MiddleMarkPenalty = 0 },
  ];

  [Fact]
  [Trait("Requirement", "AL-5")]
  public void Default_Thresholds_AreTheStartValues()
  {
    Assert.Equal(4, Default.EndOfWordThreshold);
    Assert.Equal(8, Default.InsideWordThreshold);
    Assert.Equal(8, Default.CarefulThreshold);
    Assert.Equal(4, Default.MinInsideWordLetters);
    Assert.Equal(5, Default.MinPartLetters);
    Assert.Equal(3, Default.ContextBonus);
  }

  [Theory]
  [MemberData(nameof(InvalidOptions), DisableDiscoveryEnumeration = true)]
  [Trait("Requirement", "AL-5")]
  public void Detector_InvalidOptions_Throws(DetectionOptions options) =>
    Assert.Throws<ArgumentException>(() => new LanguageDetector(Empty(Language.Russian), Empty(Language.English), options));

  [Fact]
  [Trait("Requirement", "AL-1")]
  public void Detector_SwappedModels_Throws() =>
    Assert.Throws<ArgumentException>(() => new LanguageDetector(Empty(Language.English), Empty(Language.Russian)));

  private static LanguageModel Empty(Language language) =>
    TestLanguageModel.Create(language, new Dictionary<string, double>(), [], []);
}
