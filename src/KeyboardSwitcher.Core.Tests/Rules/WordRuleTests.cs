using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Tests.Layouts;

namespace KeyboardSwitcher.Core.Tests.Rules;

public class WordRuleTests
{
  [Fact]
  [Trait("Requirement", "FR-51")]
  [Trait("Requirement", "FR-52")]
  public void TryCreate_OnlyTextAndAction_MatchesTheWholeWordAndTheLetterCase()
  {
    var isCreated = WordRule.TryCreate("DBase", WordRuleAction.DoNotCorrect, out var rule, out var error);

    Assert.True(isCreated);
    Assert.Null(error);
    Assert.Equal("DBase", rule!.Text);
    Assert.Equal(WordRuleAction.DoNotCorrect, rule.Action);
    Assert.Equal(WordRuleMatch.WholeWord, rule.Match);
    Assert.True(rule.IsCaseSensitive);
    Assert.Null(rule.VariantLanguage);
  }

  [Theory]
  [InlineData(WordRuleMatch.WholeWord, true)]
  [InlineData(WordRuleMatch.Start, false)]
  [InlineData(WordRuleMatch.AnyPart, true)]
  [Trait("Requirement", "FR-51")]
  [Trait("Requirement", "FR-52")]
  public void TryCreate_DoNotCorrect_AcceptsEveryMatchType(WordRuleMatch match, bool isCaseSensitive)
  {
    Assert.True(WordRule.TryCreate("DB", WordRuleAction.DoNotCorrect, out var rule, out _, match, isCaseSensitive));
    Assert.Equal(match, rule.Match);
    Assert.Equal(isCaseSensitive, rule.IsCaseSensitive);
  }

  [Theory]
  [InlineData(WordRuleMatch.Start)]
  [InlineData(WordRuleMatch.AnyPart)]
  [Trait("Requirement", "FR-51")]
  public void TryCreate_VariantForAPartOfAWord_IsRefused(WordRuleMatch match) =>
    AssertRefused(WordRuleError.VariantNeedsWholeWord, "VS", WordRuleAction.AlwaysThisVariant, match);

  [Theory]
  [InlineData(null, WordRuleError.EmptyText)]
  [InlineData("", WordRuleError.EmptyText)]
  [InlineData(" ", WordRuleError.InvalidCharacter)]
  [InlineData("VS Code", WordRuleError.InvalidCharacter)]
  [InlineData("VS\0", WordRuleError.InvalidCharacter)]
  [InlineData("VS\U0001F600", WordRuleError.UntypableCharacter)]
  [Trait("Requirement", "FR-50")]
  public void TryCreate_TextThatIsNotAWord_IsRefused(string? text, WordRuleError expected)
  {
    AssertRefused(expected, text, WordRuleAction.DoNotCorrect);
    AssertRefused(expected, text, WordRuleAction.AlwaysThisVariant);
  }

  [Fact]
  [Trait("Requirement", "FR-50")]
  public void TryCreate_UndefinedOption_IsRefused()
  {
    AssertRefused(WordRuleError.UndefinedOption, "VS", (WordRuleAction)7);
    AssertRefused(WordRuleError.UndefinedOption, "VS", WordRuleAction.DoNotCorrect, (WordRuleMatch)7);
  }

  [Theory]
  [InlineData("VS", Language.English)]
  [InlineData("C++", Language.English)]
  [InlineData(".NET", Language.English)]
  [InlineData("v2", Language.English)]
  [InlineData("don't", Language.English)]
  [InlineData("мы", Language.Russian)]
  [InlineData("Ёж", Language.Russian)]
  [Trait("Requirement", "FR-56")]
  public void TryCreate_Variant_TakesTheLanguageFromItsLetters(string text, Language expected)
  {
    Assert.True(WordRule.TryCreate(text, WordRuleAction.AlwaysThisVariant, out var rule, out _));
    Assert.Equal(expected, rule.VariantLanguage);
  }

  [Theory]
  [InlineData("42")]
  [InlineData("'")]
  [InlineData(":)")]
  [InlineData("VSник")]
  [InlineData("λ")]
  [Trait("Requirement", "FR-56")]
  public void TryCreate_TextWithoutOneLanguage_IsOnlyAllowedForDoNotCorrect(string text)
  {
    AssertRefused(WordRuleError.VariantNeedsOneLanguage, text, WordRuleAction.AlwaysThisVariant);
    Assert.True(WordRule.TryCreate(text, WordRuleAction.DoNotCorrect, out _, out _));
  }

  [Fact]
  [Trait("Requirement", "FR-50")]
  public void TryCreate_LongText_IsAcceptedUpToTheLongestWord()
  {
    var longest = new string('a', WordRule.MaxTextLength);

    Assert.True(WordRule.TryCreate(longest, WordRuleAction.DoNotCorrect, out _, out _));
    AssertRefused(WordRuleError.TextTooLong, longest + "a", WordRuleAction.DoNotCorrect);
  }

  /// <summary>"-" and "_" end a word in both layouts, "#" only in the English one, and "." is a Russian letter.</summary>
  [Theory]
  [InlineData("VS", WordRuleAction.DoNotCorrect, true)]
  [InlineData("мы", WordRuleAction.DoNotCorrect, true)]
  [InlineData(".NET", WordRuleAction.DoNotCorrect, true)]
  [InlineData("C++", WordRuleAction.DoNotCorrect, true)]
  [InlineData("C#", WordRuleAction.DoNotCorrect, false)]
  [InlineData("C#", WordRuleAction.AlwaysThisVariant, true)]
  [InlineData("e-mail", WordRuleAction.DoNotCorrect, false)]
  [InlineData("e-mail", WordRuleAction.AlwaysThisVariant, false)]
  [InlineData("my_word", WordRuleAction.AlwaysThisVariant, false)]
  [InlineData("λ", WordRuleAction.DoNotCorrect, false)]
  [InlineData("VSник", WordRuleAction.DoNotCorrect, false)]
  [Trait("Requirement", "FR-50")]
  public void CanMatch_Characters_DependOnTheLayouts(string text, WordRuleAction action, bool expected)
  {
    Assert.True(WordRule.TryCreate(text, action, out var rule, out _));

    Assert.Equal(expected, rule.CanMatch(StandardLayouts.Both));
  }

  [Fact]
  [Trait("Requirement", "SEC-2")]
  public void ToString_Rule_HidesTheText()
  {
    Assert.True(WordRule.TryCreate("Secret", WordRuleAction.AlwaysThisVariant, out var rule, out _));

    Assert.Equal(nameof(WordRule), rule.ToString());
  }

  private static void AssertRefused(
    WordRuleError expected,
    string? text,
    WordRuleAction action,
    WordRuleMatch match = WordRuleMatch.WholeWord)
  {
    Assert.False(WordRule.TryCreate(text, action, out var rule, out var error, match));
    Assert.Null(rule);
    Assert.Equal(expected, error);
  }
}
