namespace KeyboardSwitcher.DictionaryBuilder.Tests;

public class SentenceSamplerTests
{
  private const int Many = 1_000;

  [Fact]
  [Trait("Requirement", "TST-3")]
  public void ReadExport_SentenceWithoutAuthor_IsLeftOut()
  {
    var sentences = SentenceSampler.ReadExport(
    [
      "12\teng\tFirst text.\tauthor\t0000-00-00 00:00:00\t2020-01-01 00:00:00",
      "13\teng\tSecond text.\t\\N\t\\N\t\\N",
    ]);

    Assert.Equal([new Sentence(12, "author", "First text.")], sentences);
  }

  [Theory]
  [InlineData("12\teng\ttext")]
  [InlineData("x\teng\ttext\tauthor\t\\N\t\\N")]
  [Trait("Requirement", "TST-3")]
  public void ReadExport_WrongLine_Throws(string line) =>
    Assert.Throws<InvalidDataException>(() => SentenceSampler.ReadExport([line]).ToList());

  [Fact]
  [Trait("Requirement", "TST-3")]
  public void Draw_OtherOrderOfTheExport_GivesTheSameDisjointSamples()
  {
    var sentences = Enumerable.Range(1, 100).Select(id => new Sentence(id, "author", $"word{id}")).ToList();
    var sampler = new SentenceSampler(20, Many);

    var samples = sampler.Draw(sentences, sampleCount: 2);

    Assert.All(samples, sample => Assert.Equal(20, sample.Count));
    Assert.Empty(samples[0].Intersect(samples[1]));
    Assert.Equal(samples, sampler.Draw(Enumerable.Reverse(sentences), sampleCount: 2));
    Assert.NotEqual(Enumerable.Range(1, 20), samples[0].Select(sentence => sentence.Id).Order());
  }

  [Theory]
  [InlineData("Good morning!", "good morning", 1)]
  [InlineData("Tom went to Boston.", "Mary went to Boston!", 1)]
  [InlineData("Tom went to Boston.", "Mary went to Paris.", 2)]
  [InlineData("Thank you, Tom.", "Thank you, Mary.", 2)]
  [InlineData("Good morning!", "2 + 2 = 4", 1)]
  [Trait("Requirement", "TST-3")]
  public void Draw_NearDuplicateOrNoWords_IsLeftOut(string first, string second, int expected)
  {
    Sentence[] sentences = [new(1, "a", first), new(2, "b", second)];
    var single = new SentenceSampler(1, Many);

    if (expected == 2)
    {
      Assert.Equal(2, single.Draw(sentences, sampleCount: 2).Count);
    }
    else
    {
      Assert.Throws<InvalidDataException>(() => single.Draw(sentences, sampleCount: 2));
    }
  }

  [Fact]
  [Trait("Requirement", "TST-3")]
  public void Draw_ProductiveAuthor_IsLimitedInEverySample()
  {
    var sentences = Enumerable.Range(1, 60).Select(id => new Sentence(id, id <= 40 ? "many" : $"author{id}", $"word{id}"));

    var samples = new SentenceSampler(10, maxPerAuthor: 3).Draw(sentences, sampleCount: 2);

    Assert.All(samples, sample => Assert.InRange(sample.Count(sentence => sentence.Author == "many"), 1, 3));
  }
}
