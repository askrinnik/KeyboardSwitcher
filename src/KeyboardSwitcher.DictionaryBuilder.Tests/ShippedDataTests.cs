using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.DictionaryBuilder.Tests;

/// <summary>Checks the files in <c>data/</c>.</summary>
public class ShippedDataTests
{
  [Theory]
  [InlineData(Language.Russian, "ru", 1_400_000, "привет", "Ёлками", "wpf")]
  [InlineData(Language.English, "en", 220_000, "hello", "Don't", "привет")]
  [Trait("Requirement", "AL-1")]
  public void WordFile_CurrentFormat_KnowsForms(
    Language language, string code, int minCount, string common, string form, string unknown)
  {
    using var stream = Open($"words.{code}.dat");
    var words = WordList.Read(stream, language);

    Assert.True(words.Count > minCount);
    Assert.True(words.TryGetWord(common, out var info) && info.LogFrequency > 9);
    Assert.True(words.TryGetWord(form, out _));
    Assert.False(words.TryGetWord(unknown, out _));
  }

  [Theory]
  [InlineData("wpf")]
  [InlineData("jwt")]
  [InlineData("fpv")]
  [InlineData("rgb")]
  [InlineData("csv")]
  [Trait("Requirement", "AL-1")]
  public void WordFile_TermFromTheAnalysis_IsMarked(string term)
  {
    using var stream = Open("words.en.dat");

    Assert.True(WordList.Read(stream, Language.English).TryGetWord(term, out var info));
    Assert.True(info.IsTechnicalTerm);
  }

  [Theory]
  [InlineData(Language.Russian, "ru", "ого", "ъъъ")]
  [InlineData(Language.English, "en", "ing", "qqq")]
  [Trait("Requirement", "AL-2")]
  public void TrigramFile_CurrentFormat_TellsUsualFromImpossible(Language language, string code, string usual, string impossible)
  {
    using var stream = Open($"trigrams.{code}.dat");
    var model = TrigramModel.Read(stream, language);

    Assert.True(model.GetLogProbability(usual[0], usual[1], usual[2]) > -2);
    Assert.True(model.GetLogProbability(impossible[0], impossible[1], impossible[2]) < -8);
  }

  [Fact]
  [Trait("Requirement", "AL-1")]
  public void TermLists_BothLanguages_AreValidAndDoNotShareKeys()
  {
    var english = TermList.Read(File.ReadLines(PathOf("technical-terms.en.txt")), Language.English);
    var russian = TermList.Read(File.ReadLines(PathOf("technical-terms.ru.txt")), Language.Russian);

    Assert.DoesNotContain(russian.Select(term => KeyTwin.Of(term, Language.Russian)), twin => twin is not null && english.Contains(twin));
  }

  [Theory]
  [InlineData("two words")]
  [InlineData("mp3")]
  [InlineData("one\nONE")]
  [Trait("Requirement", "AL-7")]
  public void TermList_InvalidLine_Throws(string text) =>
    Assert.Throws<InvalidDataException>(() => TermList.Read(text.Split('\n'), Language.English));

  private static FileStream Open(string name) => File.OpenRead(PathOf(name));

  private static string PathOf(string name) => Path.Combine(AppContext.BaseDirectory, "data", name);
}
