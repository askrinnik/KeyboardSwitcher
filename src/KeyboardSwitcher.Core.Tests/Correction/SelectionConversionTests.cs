using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Tests.Layouts;

namespace KeyboardSwitcher.Core.Tests.Correction;

public class SelectionConversionTests
{
  [Theory]
  [InlineData("Ghbdtn? vbh", "Привет, мир", Language.Russian)]
  [InlineData("Руддщ цщкдв", "Hello world", Language.English)]
  [InlineData("ghbdtn\r\n\tvbh 42\n", "привет\r\n\tмир 42\n", Language.Russian)]
  [Trait("Requirement", "FR-33")]
  public void TryConvert_LettersOfOneAlphabet_DecideAndTheActiveLayoutDoesNot(
    string text, string expected, Language expectedLayout)
  {
    foreach (var active in new Language?[] { Language.Russian, Language.English, null })
    {
      Assert.True(SelectionConversion.TryConvert(text, StandardLayouts.Both, active, out var converted, out var layout));

      Assert.Equal(expected, converted);
      Assert.Equal(expectedLayout, layout);
    }
  }

  [Theory]
  [InlineData("ghbdtn мир", "привет мир", Language.Russian)]
  [InlineData("руддщ the", "hello the", Language.English)]
  [Trait("Requirement", "FR-33")]
  public void TryConvert_BothAlphabets_ConvertsTheLargerPartAndKeepsTheOther(
    string text, string expected, Language expectedLayout)
  {
    Assert.True(SelectionConversion.TryConvert(
      text, StandardLayouts.Both, Language.Russian, out var converted, out var layout));

    Assert.Equal(expected, converted);
    Assert.Equal(expectedLayout, layout);
  }

  [Theory]
  [InlineData("мир vbh", Language.English, "мир мир")]
  [InlineData("мир vbh", Language.Russian, "vbh vbh")]
  [InlineData("[]", Language.English, "хъ")]
  [InlineData("?", Language.Russian, "&")]
  [Trait("Requirement", "FR-33")]
  public void TryConvert_LettersDoNotDecide_TakesTheActiveLayoutAsTheSource(
    string text, Language active, string expected)
  {
    Assert.True(SelectionConversion.TryConvert(text, StandardLayouts.Both, active, out var converted, out _));

    Assert.Equal(expected, converted);
  }

  [Theory]
  [InlineData("[]", "хъ")]
  [InlineData("vbh", "мир")]
  [InlineData("мир", "vbh")]
  [Trait("Requirement", "FR-5")]
  public void TryConvert_ForeignLayout_ChoosesByTheText(string text, string expected)
  {
    Assert.True(SelectionConversion.TryConvert(
      text, StandardLayouts.Both, activeLayout: null, out var converted, out _));

    Assert.Equal(expected, converted);
  }

  [Theory]
  [InlineData("")]
  [InlineData("2026 - 41\r\n")]
  [InlineData("日本語")]
  [Trait("Requirement", "FR-94")]
  public void TryConvert_NothingToConvert_ReturnsFalse(string text)
  {
    Assert.False(SelectionConversion.TryConvert(
      text, StandardLayouts.Both, Language.English, out var converted, out _));

    Assert.Null(converted);
  }

  [Theory]
  [InlineData("Ghbdtn? vbh!")]
  [InlineData("Объём: 5 № \"ё\"")]
  [Trait("Requirement", "FR-33")]
  public void TryConvert_Twice_BringsTheTextBack(string text)
  {
    Assert.True(SelectionConversion.TryConvert(
      text, StandardLayouts.Both, Language.English, out var converted, out var layout));

    Assert.True(SelectionConversion.TryConvert(converted, StandardLayouts.Both, layout, out var back, out _));
    Assert.Equal(text, back);
  }
}
