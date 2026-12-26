using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.Windows.Tests.Shell;

[Trait("Requirement", "FR-82")]
public sealed class TextScaleTests
{
  [Theory]
  [InlineData(null, 1)]
  [InlineData(100, 1)]
  [InlineData(150, 1.5)]
  [InlineData(225, 2.25)]
  [InlineData(0, 1)]
  [InlineData(10000, 2.25)]
  [InlineData("150", 1)]
  public void ToFactor_ValueOfTheRegistry_IsAUsableFactor(object? value, double expected) =>
    Assert.Equal(expected, TextScale.ToFactor(value));

  [Fact]
  public void Read_ThisComputer_IsInTheRangeOfWindows() => Assert.InRange(TextScale.Read(), 1, 2.25);
}
