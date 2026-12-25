using KeyboardSwitcher.Core.Input;

namespace KeyboardSwitcher.Core.Tests.Input;

public class KeyClassifierTests
{
  [Theory]
  [InlineData(KeyClass.Text, "20 30-39 41-5A 60-6F BA-C2 DB-DF E2")]
  [InlineData(KeyClass.Enter, "0D")]
  [InlineData(KeyClass.Tab, "09")]
  [InlineData(KeyClass.Backspace, "08")]
  [InlineData(KeyClass.Navigation, "0C 21-28 2E")]
  [InlineData(KeyClass.PrintScreen, "2C")]
  [InlineData(KeyClass.Neutral, "10-12 14 5B-5C 5F 90-91 A0-A5 AD-B7 FF")]
  [InlineData(KeyClass.Other, "00-07 0A-0B 0E-0F 13 15-1F 29-2B 2D 2F 3A-40 5D-5E 70-8F 92-9F A6-AC B8-B9 C3-DA E0-E1 E3-FE")]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "FR-61")]
  [Trait("Requirement", "FR-66")]
  public void Classify_EveryVirtualKeyCode_HasOneClass(KeyClass expected, string codes)
  {
    var inClass = codes.Split(' ').SelectMany(Expand).ToArray();

    Assert.Equal(inClass, Enumerable.Range(0, 256).Where(code => KeyClassifier.Classify((byte)code) == expected));
  }

  [Fact]
  [Trait("Requirement", "SEC-3")]
  public void ToString_KeyEvent_HidesTheKey() =>
    Assert.Equal(nameof(KeyEvent), new KeyEvent(new(0x1E), 0x41).ToString());

  private static IEnumerable<int> Expand(string range)
  {
    var limits = range.Split('-').Select(code => Convert.ToInt32(code, 16)).ToArray();
    return Enumerable.Range(limits[0], limits[^1] - limits[0] + 1);
  }
}
