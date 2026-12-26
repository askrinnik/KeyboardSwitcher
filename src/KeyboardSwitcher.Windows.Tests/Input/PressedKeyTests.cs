using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Input;

namespace KeyboardSwitcher.Windows.Tests.Input;

public class PressedKeyTests
{
  [Theory]
  [InlineData(0x03, 0x01460001, HotkeyKey.Pause)]
  [InlineData(0x03, 0x00460001, HotkeyKey.ScrollLock)]
  [InlineData(0x13, 0x00450001, HotkeyKey.Pause)]
  [InlineData(0x13, 0x01450001, (HotkeyKey)0x90)]
  [InlineData(0x41, 0x001E0001, HotkeyKey.A)]
  [InlineData(0x41, 0, HotkeyKey.A)]
  [Trait("Requirement", "FR-36")]
  public void Read_KeyMessage_GivesTheKeyThatTheHookGives(byte virtualKey, int details, HotkeyKey expected) =>
    Assert.Equal((byte)expected, PressedKey.Read(virtualKey, details));
}
