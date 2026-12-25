using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Tests.Detection;

public class LanguageModelTests
{
  private const int EnglishSymbols = 28;

  [Fact]
  [Trait("Requirement", "AL-1")]
  [Trait("Requirement", "AL-2")]
  public void Read_BothFiles_GivesWordsAndTrigrams()
  {
    var model = LanguageModel.Read(WordFile(), TrigramFile(), Language.English);

    Assert.Equal(Language.English, model.Language);
    Assert.True(model.Words.TryGetWord("secret", out _));
    Assert.Equal(0, model.Trigrams.GetLogProbability('a', 'b', 'c'));
  }

  [Fact]
  [Trait("Requirement", "AL-7")]
  [Trait("Requirement", "SEC-2")]
  public void Read_DamagedFile_ThrowsWithoutContent()
  {
    var damagedWords = WordFile();
    damagedWords.SetLength(damagedWords.Length - 1);
    var damagedTrigrams = TrigramFile();
    damagedTrigrams.SetLength(damagedTrigrams.Length - 1);

    var wordError = Assert.Throws<LanguageDataException>(() => LanguageModel.Read(damagedWords, TrigramFile(), Language.English));
    Assert.DoesNotContain("secret", wordError.ToString(), StringComparison.OrdinalIgnoreCase);
    Assert.Throws<LanguageDataException>(() => LanguageModel.Read(WordFile(), damagedTrigrams, Language.English));
  }

  [Fact]
  [Trait("Requirement", "AL-7")]
  public void Read_OtherLanguageOrSwappedFiles_Throws()
  {
    Assert.Throws<LanguageDataException>(() => LanguageModel.Read(WordFile(), TrigramFile(), Language.Russian));
    Assert.Throws<LanguageDataException>(() => LanguageModel.Read(TrigramFile(), WordFile(), Language.English));
  }

  private static MemoryStream WordFile()
  {
    var stream = new MemoryStream();
    WordListWriter.Write(stream, Language.English, [KeyValuePair.Create("secret", new WordInfo(1))]);
    stream.Position = 0;

    return stream;
  }

  private static MemoryStream TrigramFile()
  {
    var stream = new MemoryStream();
    TrigramModelWriter.Write(stream, Language.English, new double[EnglishSymbols, EnglishSymbols, EnglishSymbols]);
    stream.Position = 0;

    return stream;
  }
}
