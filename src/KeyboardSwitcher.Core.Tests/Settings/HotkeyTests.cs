using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Core.Tests.Settings;

public class HotkeyTests
{
  [Fact]
  [Trait("Requirement", "FR-30")]
  [Trait("Requirement", "FR-33")]
  public void Default_Hotkeys_ArePauseAndShiftPause()
  {
    Assert.Equal("Pause", HotkeySettings.Default.ConvertWord.ToText());
    Assert.Equal("Shift+Pause", HotkeySettings.Default.ConvertSelection.ToText());
  }

  [Theory]
  [InlineData("Pause", "Pause")]
  [InlineData("F12", "F12")]
  [InlineData("Shift+F1", "Shift+F1")]
  [InlineData("ScrollLock", "ScrollLock")]
  [InlineData("ctrl+PAUSE", "Ctrl+Pause")]
  [InlineData("shift+pause", "Shift+Pause")]
  [InlineData("Shift + Alt + Ctrl + F9", "Ctrl+Alt+Shift+F9")]
  [InlineData("Ctrl+Digit1", "Ctrl+Digit1")]
  [InlineData("Alt+Backspace", "Alt+Backspace")]
  [Trait("Requirement", "FR-36")]
  public void TryParse_UsableCombination_GivesTheStableText(string text, string expected)
  {
    Assert.True(Hotkey.TryParse(text, out var hotkey, out var error));
    Assert.Null(error);
    Assert.Equal(expected, hotkey.ToText());
  }

  [Theory]
  [InlineData(null, HotkeyError.NoKey)]
  [InlineData(" ", HotkeyError.NoKey)]
  [InlineData("Ctrl", HotkeyError.NoKey)]
  [InlineData("Ctrl+Shift", HotkeyError.NoKey)]
  [InlineData("None", HotkeyError.UnknownKey)]
  [InlineData("Ctrl+", HotkeyError.UnknownKey)]
  [InlineData("Ctrl+19", HotkeyError.UnknownKey)]
  [InlineData("Ctrl+K+L", HotkeyError.UnknownKey)]
  [InlineData("Ctrl+Ж", HotkeyError.UnknownKey)]
  [InlineData("A", HotkeyError.NeedsModifier)]
  [InlineData("Shift+A", HotkeyError.NeedsModifier)]
  [InlineData("Digit7", HotkeyError.NeedsModifier)]
  [InlineData("Numpad7", HotkeyError.NeedsModifier)]
  [InlineData("Enter", HotkeyError.NeedsModifier)]
  [InlineData("Space", HotkeyError.NeedsModifier)]
  [InlineData("Tab", HotkeyError.NeedsModifier)]
  [InlineData("Shift+Tab", HotkeyError.NeedsModifier)]
  [InlineData("Backspace", HotkeyError.NeedsModifier)]
  [InlineData("Delete", HotkeyError.NeedsModifier)]
  [InlineData("Escape", HotkeyError.NeedsModifier)]
  [InlineData("Left", HotkeyError.NeedsModifier)]
  [InlineData("Ctrl+Alt+Delete", HotkeyError.Reserved)]
  [InlineData("Win+L", HotkeyError.Reserved)]
  [InlineData("Alt+Tab", HotkeyError.Reserved)]
  [InlineData("Alt+Shift+Tab", HotkeyError.Reserved)]
  [InlineData("Ctrl+Escape", HotkeyError.Reserved)]
  [InlineData("Alt+F4", HotkeyError.Reserved)]
  [InlineData("Win+Space", HotkeyError.Reserved)]
  [InlineData("Win+Pause", HotkeyError.Reserved)]
  [InlineData("Ctrl+Win+K", HotkeyError.Reserved)]
  [InlineData("Ctrl+C", HotkeyError.Reserved)]
  [InlineData("Shift+Insert", HotkeyError.Reserved)]
  [InlineData("Ctrl+Alt+E", HotkeyError.TypesCharacter)]
  [InlineData("Ctrl+Alt+Shift+Digit8", HotkeyError.TypesCharacter)]
  [InlineData("Ctrl+Alt+Space", HotkeyError.TypesCharacter)]
  [InlineData("Alt+Numpad0", HotkeyError.TypesCharacter)]
  [Trait("Requirement", "FR-36")]
  public void TryParse_UnusableCombination_TellsTheReason(string? text, HotkeyError expected)
  {
    Assert.False(Hotkey.TryParse(text, out var hotkey, out var error));
    Assert.Null(hotkey);
    Assert.Equal(expected, error);
  }

  [Theory]
  [InlineData((HotkeyKey)0x03, HotkeyModifiers.Ctrl)]
  [InlineData(HotkeyKey.Pause, (HotkeyModifiers)16)]
  [Trait("Requirement", "FR-36")]
  public void TryCreate_UndefinedValue_IsAnUnknownKey(HotkeyKey key, HotkeyModifiers modifiers)
  {
    Assert.False(Hotkey.TryCreate(key, modifiers, out _, out var error));
    Assert.Equal(HotkeyError.UnknownKey, error);
  }

  [Fact]
  [Trait("Requirement", "FR-36")]
  public void TryParse_TextOfEveryKey_GivesTheSameKey()
  {
    foreach (var key in Enum.GetValues<HotkeyKey>().Where(key => key != HotkeyKey.None))
    {
      // Each key can be used with one of these.
      Assert.True(
        Hotkey.TryCreate(key, HotkeyModifiers.Alt | HotkeyModifiers.Shift, out var hotkey, out _)
        || Hotkey.TryCreate(key, HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, out hotkey, out _)
        || Hotkey.TryCreate(key, HotkeyModifiers.Ctrl, out hotkey, out _));
      Assert.True(Hotkey.TryParse(hotkey.ToText(), out var parsed, out _));
      Assert.Equal(hotkey, parsed);
    }
  }

  [Theory]
  [InlineData("Pause", false)]
  [InlineData("Ctrl+Pause", false)]
  [InlineData("Shift+Pause", false)]
  [InlineData("ScrollLock", false)]
  [InlineData("F13", false)]
  [InlineData("Ctrl+F12", false)]
  [InlineData("Alt+Shift+K", false)]
  [InlineData("F5", true)]
  [InlineData("Insert", true)]
  [InlineData("Ctrl+B", true)]
  [InlineData("Ctrl+Shift+T", true)]
  [InlineData("Alt+Left", true)]
  [InlineData("Ctrl+Backspace", true)]
  [Trait("Requirement", "FR-36")]
  public void IsUsedByPrograms_Combination_TellsWhetherProgramsLoseAFunction(string text, bool expected)
  {
    Assert.True(Hotkey.TryParse(text, out var hotkey, out _));
    Assert.Equal(expected, hotkey.IsUsedByPrograms);
  }

  [Fact]
  [Trait("Requirement", "FR-36")]
  public void TryCreate_SameCombinationTwice_IsAConflict()
  {
    Assert.True(Hotkey.TryParse("Ctrl+Pause", out var first, out _));
    Assert.True(Hotkey.TryParse("ctrl+pause", out var second, out _));

    Assert.False(HotkeySettings.TryCreate(first, second, out var settings, out var error));
    Assert.Null(settings);
    Assert.Equal(HotkeyError.UsedTwice, error);
  }

  [Fact]
  [Trait("Requirement", "SEC-2")]
  public void ToString_Hotkey_HidesTheKeys()
  {
    Assert.Equal(nameof(Hotkey), HotkeySettings.Default.ConvertWord.ToString());
    Assert.DoesNotContain("Pause", AppSettings.Default.ToString(), StringComparison.Ordinal);
  }
}
