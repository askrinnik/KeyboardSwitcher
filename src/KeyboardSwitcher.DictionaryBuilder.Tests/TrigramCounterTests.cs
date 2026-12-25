using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.DictionaryBuilder.Tests;

public class TrigramCounterTests
{
  [Fact]
  [Trait("Requirement", "AL-2")]
  public void Estimate_AnyWords_GivesProbabilitiesThatAddUpToOne()
  {
    var table = Estimate(("кот", 5), ("код", 0));
    var symbols = table.GetLength(0);

    for (var a = 0; a < symbols; a++)
    {
      for (var b = 0; b < symbols; b++)
      {
        Assert.Equal(1, Enumerable.Range(0, symbols).Sum(c => Math.Exp(table[a, b, c])), 9);
      }
    }
  }

  [Fact]
  [Trait("Requirement", "AL-2")]
  public void Estimate_SeenRareAndImpossibleTrigram_AreInThisOrder()
  {
    var table = Estimate(("кот", 5), ("код", 0));
    double After(char letter) => table[IndexOf('к'), IndexOf('о'), IndexOf(letter)];

    Assert.True(After('т') > After('д'));
    Assert.True(After('д') > After('ъ'));
  }

  [Fact]
  [Trait("Requirement", "AL-2")]
  public void Estimate_TechnicalTerm_IsNotCounted()
  {
    var word = KeyValuePair.Create("кот", WordInfo.Create(5, isTechnicalTerm: false));
    var term = KeyValuePair.Create("фпв", WordInfo.Create(5, isTechnicalTerm: true));

    Assert.Equal(
      TrigramCounter.Estimate(Language.Russian, [word]), TrigramCounter.Estimate(Language.Russian, [word, term]));
  }

  private static double[,,] Estimate(params (string Word, double Uses)[] words) =>
    TrigramCounter.Estimate(
      Language.Russian,
      words.Select(entry => KeyValuePair.Create(entry.Word, WordInfo.Create(entry.Uses, isTechnicalTerm: false))));

  private static int IndexOf(char letter) => WordAlphabet.Of(Language.Russian).IndexOf(letter) + 1;
}
