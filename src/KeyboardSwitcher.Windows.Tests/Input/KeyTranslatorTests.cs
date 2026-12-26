using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Input;
using static KeyboardSwitcher.Windows.Tests.Input.HookEvents;

namespace KeyboardSwitcher.Windows.Tests.Input;

public class KeyTranslatorTests
{
  private const byte LeftAlt = 0xA4;
  private const byte RightCtrl = 0xA3;
  private const byte LeftWin = 0x5B;

  private readonly FakeInputSystem _system = new();
  private readonly KeyTranslator _translator;

  public KeyTranslatorTests() => _translator = new(_system);

  [Fact]
  [Trait("Requirement", "FR-4")]
  public void Translate_OrdinaryKey_KeepsPlaceAndDirection()
  {
    Assert.Equal(new KeyEvent(new(AScan), A), Send(A, AScan));
    Assert.Equal(new KeyEvent(new(AScan), A, IsDown: false), Send(A, AScan, isDown: false));
    Assert.Equal(new KeyEvent(new(0x35, IsExtended: true), 0x6F), Send(0x6F, 0x35, isExtended: true));
  }

  [Theory]
  [InlineData(0x00)]
  [InlineData(0x80)]
  [InlineData(0xFF)]
  [Trait("Requirement", "FR-4")]
  public void Translate_NoUsableScanCode_HasNoPlace(byte scanCode) =>
    Assert.Equal(default, Send(A, scanCode).Key);

  [Theory]
  [InlineData(0x03, 0x46, true, HotkeyKey.Pause)]
  [InlineData(0x03, 0x46, false, HotkeyKey.ScrollLock)]
  [InlineData(0x03, 0x00, false, HotkeyKey.Pause)]
  [InlineData(0x13, 0x45, false, HotkeyKey.Pause)]
  [InlineData(0x91, 0x46, false, HotkeyKey.ScrollLock)]
  [InlineData(0x13, 0x45, true, (HotkeyKey)0x90)]
  [Trait("Requirement", "FR-33")]
  public void Translate_KeysThatCtrlChanges_AreTheKeysOfTheUser(
    byte virtualKey, byte scanCode, bool isExtended, HotkeyKey expected) =>
    Assert.Equal((byte)expected, Send(virtualKey, scanCode, isExtended: isExtended).VirtualKey);

  [Theory]
  [InlineData(LeftShift, HotkeyModifiers.Shift)]
  [InlineData(RightShift, HotkeyModifiers.Shift)]
  [InlineData(LeftCtrl, HotkeyModifiers.Ctrl)]
  [InlineData(RightCtrl, HotkeyModifiers.Ctrl)]
  [InlineData(LeftAlt, HotkeyModifiers.Alt)]
  [InlineData(RightAlt, HotkeyModifiers.Alt)]
  [InlineData(LeftWin, HotkeyModifiers.Win)]
  [InlineData(0x5C, HotkeyModifiers.Win)]
  [Trait("Requirement", "FR-62")]
  public void Translate_ModifierIsDown_BelongsToOtherKeysOnly(byte modifier, HotkeyModifiers expected)
  {
    _system.Down.Add(modifier);

    Assert.Equal(expected, Send(A, AScan).Modifiers);
    Assert.Equal(HotkeyModifiers.None, Send(modifier).Modifiers);
    Assert.Equal(HotkeyModifiers.None, Send(modifier, isDown: false).Modifiers);
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  public void Translate_KeysAreHeld_FollowsTheEventsAndNotWindows()
  {
    _system.Down.Add(LeftCtrl);
    Send(A, AScan);

    // Windows knows neither the release of Ctrl nor the press of Shift.
    Send(LeftCtrl, isDown: false, isHolding: true);
    Send(LeftShift, isHolding: true);
    Assert.Equal(HotkeyModifiers.Shift, Send(A, AScan, isHolding: true).Modifiers);

    // One Shift is still down.
    Send(RightShift, isHolding: true);
    Send(LeftShift, isDown: false, isHolding: true);
    Assert.Equal(HotkeyModifiers.Shift, Send(A, AScan, isHolding: true).Modifiers);
    Send(RightShift, isDown: false, isHolding: true);
    Assert.Equal(HotkeyModifiers.None, Send(A, AScan, isHolding: true).Modifiers);
  }

  [Fact]
  [Trait("Requirement", "SEC-5")]
  public void Translate_ReleaseWasMissed_IsCorrectWithTheNextKey()
  {
    _system.Down.Add(LeftWin);
    Assert.Equal(HotkeyModifiers.Win, Send(0x4C, 0x26).Modifiers);

    // Win+L: the lock screen gets the release.
    _system.Down.Clear();

    Assert.Equal(HotkeyModifiers.None, Send(A, AScan).Modifiers);
  }

  [Theory]
  [InlineData(new byte[] { LeftCtrl, RightAlt }, true)]
  [InlineData(new byte[] { RightCtrl, LeftAlt }, true)]
  [InlineData(new byte[] { RightAlt }, false)]
  [InlineData(new byte[] { LeftCtrl }, false)]
  [Trait("Requirement", "FR-62")]
  public void Translate_CtrlAndAlt_AreAltGr(byte[] down, bool isAltGr)
  {
    _system.Down.UnionWith(down);

    Assert.Equal(isAltGr, Send(A, AScan).IsAltGr);
  }

  [Fact]
  [Trait("Requirement", "FR-62")]
  public void Translate_AltGrWhileKeysAreHeld_IsPressedAndReleasedAsOneKey()
  {
    // Windows adds the left Ctrl with this scan code.
    Send(LeftCtrl, 0x21D, isHolding: true);
    Assert.False(Send(RightAlt, 0x38, isExtended: true, isHolding: true).IsRepeat);
    Assert.True(Send(A, AScan, isHolding: true).IsAltGr);

    Send(LeftCtrl, 0x21D, isDown: false, isHolding: true);
    Send(RightAlt, 0x38, isDown: false, isExtended: true, isHolding: true);
    Assert.Equal(HotkeyModifiers.None, Send(A, AScan, isHolding: true).Modifiers);
  }

  [Fact]
  [Trait("Requirement", "FR-62")]
  public void Translate_AltGrRepeats_IsARepetition()
  {
    Send(LeftCtrl, 0x21D);
    Send(RightAlt, 0x38, isExtended: true);
    Send(LeftCtrl, 0x21D);

    Assert.True(Send(RightAlt, 0x38, isExtended: true).IsRepeat);
  }

  [Fact]
  [Trait("Requirement", "FR-12")]
  public void Translate_CapsLock_IsTheStateOfWindows()
  {
    Assert.False(Send(0x14, 0x3A).IsCapsLockOn);
    _system.IsCapsLockOn = true;
    Assert.True(Send(A, AScan).IsCapsLockOn);
  }

  [Theory]
  [InlineData(0x64, KeyClass.Text)]
  [InlineData(0x25, KeyClass.Navigation)]
  [Trait("Requirement", "FR-61")]
  public void Translate_KeypadKey_HasTheMeaningOfNumLock(byte virtualKey, KeyClass expected)
  {
    // Windows chooses the virtual key by the state of Num Lock; the place is the same.
    var key = Send(virtualKey, 0x4B);

    Assert.Equal(new PhysicalKey(0x4B), key.Key);
    Assert.Equal(expected, KeyClassifier.Classify(key.VirtualKey));
  }

  [Fact]
  [Trait("Requirement", "FR-30")]
  public void Translate_SameKeyAgain_IsARepetitionUntilItIsReleased()
  {
    Assert.False(Send(A, AScan).IsRepeat);
    Assert.True(Send(A, AScan).IsRepeat);
    Assert.True(Send(A, AScan).IsRepeat);
    Assert.False(Send(A, AScan, isDown: false).IsRepeat);
    Assert.False(Send(A, AScan).IsRepeat);
  }

  [Fact]
  [Trait("Requirement", "FR-30")]
  public void Translate_KeysWithoutScanCode_AreToldApartByTheVirtualKey()
  {
    Assert.False(Send(A).IsRepeat);
    Assert.False(Send(0x42).IsRepeat);
    Assert.True(Send(0x42).IsRepeat);
  }

  [Fact]
  [Trait("Requirement", "FR-30")]
  public void Translate_ReleaseWasMissed_IsNoRepetitionAfterAnotherKey()
  {
    Send(A, AScan);
    Send(0x42, 0x30);

    Assert.False(Send(A, AScan).IsRepeat);
  }

  [Fact]
  [Trait("Requirement", "SEC-5")]
  public void Forget_KeyWasDown_IsNoRepetitionAfterwards()
  {
    Send(A, AScan);
    _translator.Forget();

    Assert.False(Send(A, AScan).IsRepeat);
  }

  [Fact]
  [Trait("Requirement", "SEC-5")]
  public void Forget_KeysAreHeld_ReadsTheModifiersOfWindows()
  {
    Send(LeftCtrl, isHolding: true);
    _translator.Forget();

    Assert.Equal(HotkeyModifiers.None, Send(A, AScan, isHolding: true).Modifiers);
  }

  private KeyEvent Send(
    byte virtualKey, uint scanCode = 0, bool isDown = true, bool isExtended = false, bool isHolding = false) =>
    _translator.Translate(Hook(virtualKey, scanCode, isDown, isExtended), isHolding);
}
