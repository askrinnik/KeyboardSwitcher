using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.DictionaryBuilder.Tests;

public class FrequencyListTests
{
  [Fact]
  [Trait("Requirement", "AL-1")]
  public void GetUsesPerBillion_VariantsOfAWord_AddsTheirCounts()
  {
    var list = Read(Language.Russian, "ещё 30", "еще 20", "the 50");

    Assert.Equal(0.5e9, list.GetUsesPerBillion("еще"));
    Assert.Equal(0, list.GetUsesPerBillion("нет"));
    Assert.Equal(100, list.Total);
  }

  [Theory]
  [InlineData("didn't", 100_000_000)]
  [InlineData("it's", 300_000_000)]
  [InlineData("cat's", 0)]
  [Trait("Requirement", "AL-1")]
  public void GetUsesPerBillion_SplitContraction_UsesTheRarerPart(string word, double expected) =>
    Assert.Equal(expected, Read(Language.English, "it 400", "'s 300", "'t 200", "didn 100").GetUsesPerBillion(word));

  [Fact]
  [Trait("Requirement", "AL-1")]
  public void Frequent_EntryAfterTheLimit_IsLeftOut() =>
    Assert.Equal(["one"], Read(Language.English, "one 9", "две 8", "two 7").Frequent);

  [Theory]
  [InlineData("word")]
  [InlineData("word x")]
  [InlineData(" 5")]
  [Trait("Requirement", "AL-7")]
  public void Constructor_WrongLine_Throws(string line) =>
    Assert.Throws<InvalidDataException>(() => Read(Language.English, line));

  private static FrequencyList Read(Language language, params string[] lines) =>
    new(lines, WordAlphabet.Of(language), frequentRanks: 2);
}
