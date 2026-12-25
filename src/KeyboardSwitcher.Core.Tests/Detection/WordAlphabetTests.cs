using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Tests.Detection;

public class WordAlphabetTests
{
  [Theory]
  [InlineData(Language.Russian, "Ёлка", "елка")]
  [InlineData(Language.Russian, "ОБЪЁМ", "объем")]
  [InlineData(Language.English, "Don\u2019T", "don't")]
  [Trait("Requirement", "AL-1")]
  public void TryNormalize_LettersOfTheLanguage_GivesOneForm(Language language, string text, string expected)
  {
    Assert.True(WordAlphabet.Of(language).TryNormalize(text, out var word));
    Assert.Equal(expected, word);
  }

  [Theory]
  [InlineData(Language.Russian, "")]
  [InlineData(Language.Russian, "кое-что")]
  [InlineData(Language.Russian, "нe")]
  [InlineData(Language.English, "1st")]
  [InlineData(Language.English, "café")]
  [InlineData(Language.English, "a\uFFFF")]
  [Trait("Requirement", "AL-1")]
  public void TryNormalize_OtherCharacters_ReturnsFalse(Language language, string text) =>
    Assert.False(WordAlphabet.Of(language).TryNormalize(text, out _));

  [Theory]
  [InlineData(Language.Russian, 32)]
  [InlineData(Language.English, 27)]
  [Trait("Requirement", "AL-1")]
  public void Count_EachLanguage_MatchesTheFormat(Language language, int expected) =>
    Assert.Equal(expected, WordAlphabet.Of(language).Count);
}
