using KeyboardSwitcher.Core.Detection;

namespace KeyboardSwitcher.Core.Tests.Detection;

public class WordInfoTests
{
  [Theory]
  [InlineData(0.001)]
  [InlineData(1)]
  [InlineData(2_500)]
  [InlineData(1_000_000_000)]
  [Trait("Requirement", "AL-1")]
  public void Create_CountedWord_KeepsTheRoundedLogarithm(double usesPerBillion)
  {
    var info = WordInfo.Create(usesPerBillion, isTechnicalTerm: false);

    Assert.True(info.HasFrequency);
    Assert.False(info.IsTechnicalTerm);
    Assert.Equal(Math.Max(Math.Log(usesPerBillion), 1.0 / 6), info.LogFrequency, 1.0 / 12);
  }

  [Fact]
  [Trait("Requirement", "AL-1")]
  public void Create_TermWithoutCount_HasOnlyTheMark()
  {
    var info = WordInfo.Create(0, isTechnicalTerm: true);

    Assert.True(info.IsTechnicalTerm);
    Assert.False(info.HasFrequency);
    Assert.Equal(0, info.LogFrequency);
  }
}
