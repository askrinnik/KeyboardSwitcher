using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.DictionaryBuilder.Tests;

public class WordMergerTests
{
  [Fact]
  [Trait("Requirement", "AL-1")]
  public void Normalize_Forms_KeepsWordsOnly()
  {
    Assert.Equal(["a", "nato", "it's"], WordMerger.Normalize(["a", "b", "NATO", "nato", "1st", "it's"], Language.English));
    Assert.Equal(["я", "елка"], WordMerger.Normalize(["я", "Ёлка", "елка"], Language.Russian));
  }

  [Fact]
  [Trait("Requirement", "AL-1")]
  public void Merge_DictionaryWord_IsKnownWithAndWithoutACount()
  {
    var merged = WordMerger.Merge(
      Words(Language.English, dictionary: "house abacus", frequencies: ["house 10", "other 90"]),
      Words(Language.Russian));

    Assert.Equal(["abacus", "house", "other"], merged.Keys);
    Assert.Equal(new WordInfo(0), merged["abacus"]);
    Assert.Equal(WordInfo.Create(1e8, isTechnicalTerm: false), merged["house"]);
  }

  [Theory]
  [InlineData("лол", true)]
  [InlineData("эм", false)]
  [InlineData("врн", false)]
  [InlineData("руддщ", false)]
  [InlineData("цза", false)]
  [InlineData("кое-что", false)]
  [InlineData("the", false)]
  [Trait("Requirement", "AL-1")]
  public void Merge_FrequentEntry_IsKnownOnlyIfItIsNotNoise(string entry, bool expected)
  {
    var merged = WordMerger.Merge(
      Words(Language.Russian, dictionary: "что", frequencies: [$"{entry} 10"]),
      Words(Language.English, dictionary: "hello", terms: "wpf"));

    Assert.Equal(expected, merged.ContainsKey(entry));
  }

  [Theory]
  [InlineData("wpf", true)]
  [InlineData("pub", true)]
  [InlineData("vs", false)]
  [InlineData("vtx", false)]
  [InlineData("tv", true)]
  [Trait("Requirement", "AL-1")]
  public void Merge_Term_IsMarkedUnlessTheOtherReadingIsBetterKnown(string term, bool expected)
  {
    var merged = WordMerger.Merge(
      Words(Language.English, terms: term, frequencies: ["the 999000", "tv 1000"]),
      Words(Language.Russian, dictionary: "зги мы меч ем", frequencies: ["мы 999400", "ем 500", "меч 100"]));

    Assert.Equal(expected, merged.TryGetValue(term, out var info) && info.IsTechnicalTerm);
  }

  [Fact]
  [Trait("Requirement", "AL-1")]
  public void Merge_ClashingTermThatTheDictionaryKnows_ChangesNothing()
  {
    var russian = Words(Language.Russian, dictionary: "ли", frequencies: ["ли 100"]);

    Assert.Equal(
      WordMerger.Merge(Words(Language.English, dictionary: "kb", frequencies: ["kb 1", "the 9999"]), russian),
      WordMerger.Merge(Words(Language.English, dictionary: "kb", terms: "kb", frequencies: ["kb 1", "the 9999"]), russian));
  }

  private static LanguageWords Words(
    Language language, string dictionary = "", string terms = "", string[]? frequencies = null) =>
    new(
      language,
      dictionary.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(),
      terms.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(),
      new FrequencyList(frequencies ?? [], WordAlphabet.Of(language), frequentRanks: 100));
}
