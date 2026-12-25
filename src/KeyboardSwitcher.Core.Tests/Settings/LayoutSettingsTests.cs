using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Core.Tests.Settings;

public class LayoutSettingsTests
{
  [Theory]
  [InlineData("00000419", "00000419")]
  [InlineData("a0000409", "A0000409")]
  [Trait("Requirement", "FR-1")]
  public void TryCreate_NameOfALayout_IsAccepted(string text, string expected) =>
    Assert.Equal(expected, CreateId(text).Value);

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("419")]
  [InlineData("00000000")]
  [InlineData("0000041G")]
  [InlineData(" 0000419")]
  [InlineData("000000419")]
  [Trait("Requirement", "FR-1")]
  public void TryCreate_OtherText_IsRefused(string? text)
  {
    Assert.False(LayoutId.TryCreate(text, out var id));
    Assert.Null(id);
  }

  [Fact]
  [Trait("Requirement", "FR-1")]
  public void TryCreate_OneLayoutForBothLanguages_IsRefused()
  {
    Assert.False(LayoutSettings.TryCreate(CreateId("00000419"), CreateId("00000419"), out _));
    Assert.True(LayoutSettings.TryCreate(CreateId("00000419"), CreateId("00000409"), out _));
    Assert.True(LayoutSettings.TryCreate(null, null, out _));
  }

  [Fact]
  [Trait("Requirement", "FR-6")]
  public void FindMissing_LayoutWasRemoved_ReturnsItsLanguage()
  {
    Assert.True(LayoutSettings.TryCreate(CreateId("00000419"), CreateId("A0000409"), out var layouts));

    Assert.Equal([Language.Russian], layouts.FindMissing([CreateId("a0000409"), CreateId("00000407")]));
    Assert.Empty(layouts.FindMissing([CreateId("00000419"), CreateId("A0000409")]));
  }

  [Fact]
  [Trait("Requirement", "FR-6")]
  public void FindMissing_NothingChosen_ReturnsNothing() => Assert.Empty(LayoutSettings.Default.FindMissing([]));

  private static LayoutId CreateId(string text)
  {
    Assert.True(LayoutId.TryCreate(text, out var id));
    return id;
  }
}
