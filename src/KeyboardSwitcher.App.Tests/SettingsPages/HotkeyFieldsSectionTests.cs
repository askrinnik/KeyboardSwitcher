using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

public sealed class HotkeyFieldsSectionTests
{
  private readonly SettingsDesk _desk = new();
  private readonly HotkeyFieldsSection _section;

  public HotkeyFieldsSectionTests() => _section = new(_desk.Changes);

  [Fact]
  [Trait("Requirement", "FR-36")]
  [Trait("Requirement", "FR-84")]
  public async Task Record_UsableCombination_IsSavedAndEndsTheRecording()
  {
    var field = _section.Word;
    Assert.Equal(("Pause", "Last word: Pause", ""), (field.Combination, field.FullName, field.Message));

    field.Start();
    Assert.Equal((true, "Press the keys…", field.Message), (field.IsRecording, field.Combination, _section.Texts.HotkeysPrompt));
    field.Record(HotkeyKey.F12, HotkeyModifiers.Ctrl);
    await _desk.Changes.LastChange;

    Assert.Equal((false, "Ctrl+F12", ""), (field.IsRecording, field.Combination, field.Message));
    Assert.Equal(("Ctrl+F12", "Shift+Pause"), GetSaved());
  }

  [Theory]
  [InlineData(HotkeyKey.Pause, HotkeyModifiers.Shift, "Shift+Pause is already the other hotkey")]
  [InlineData(HotkeyKey.L, HotkeyModifiers.Win, "Windows or most programs need Win+L")]
  [InlineData(HotkeyKey.C, HotkeyModifiers.Ctrl, "Windows or most programs need Ctrl+C")]
  [InlineData(HotkeyKey.Space, HotkeyModifiers.None, "Space is needed for typing")]
  [InlineData(HotkeyKey.Left, HotkeyModifiers.Shift, "Shift+Left Arrow is needed for typing")]
  [InlineData(HotkeyKey.Digit4, HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, "Ctrl+Alt+4 types a character")]
  [InlineData((HotkeyKey)0xBC, HotkeyModifiers.Ctrl, "This key cannot be a hotkey")]
  [Trait("Requirement", "FR-36")]
  public void Record_Conflict_IsExplainedAndNotSaved(HotkeyKey key, HotkeyModifiers modifiers, string expected)
  {
    var field = _section.Word;
    field.Start();

    field.Record(key, modifiers);

    Assert.StartsWith(expected, field.Message, StringComparison.Ordinal);
    Assert.Equal((true, true), (field.IsError, field.IsRecording));
    Assert.Same(HotkeySettings.Default, _desk.Saved.Hotkeys);

    field.Cancel();
    Assert.Equal((false, "Pause", ""), (field.IsRecording, field.Combination, field.Message));
  }

  [Fact]
  [Trait("Requirement", "FR-36")]
  public async Task Record_CombinationOfPrograms_IsSavedWithAWarning()
  {
    _section.Selection.Start();
    _section.Selection.Record(HotkeyKey.B, HotkeyModifiers.Ctrl);
    await _desk.Changes.LastChange;

    Assert.Equal(("Pause", "Ctrl+B"), GetSaved());
    Assert.StartsWith("Many programs use Ctrl+B", _section.Selection.Message, StringComparison.Ordinal);
    Assert.False(_section.Selection.IsError);
  }

  [Fact]
  [Trait("Requirement", "FR-33")]
  [Trait("Requirement", "FR-36")]
  public async Task Record_CtrlPause_IsSavedWithoutAWarning()
  {
    _section.Selection.Start();
    _section.Selection.Record(HotkeyKey.Pause, HotkeyModifiers.Ctrl);
    await _desk.Changes.LastChange;

    Assert.Equal(("Pause", "Ctrl+Pause"), GetSaved());
    Assert.Equal((false, ""), (_section.Selection.IsError, _section.Selection.Message));
  }

  [Fact]
  [Trait("Requirement", "FR-36")]
  public async Task Reset_ChangedHotkeys_BringsBothDefaultsBack()
  {
    var desk = new SettingsDesk(hotkeys: ("Shift+Pause", "Pause"));
    var section = new HotkeyFieldsSection(desk.Changes);

    section.Reset.Execute(null);
    await desk.Changes.LastChange;

    Assert.Equal(HotkeySettings.Default, desk.Saved.Hotkeys);
    Assert.Equal(("Pause", "Shift+Pause"), (section.Word.Combination, section.Selection.Combination));
    Assert.EndsWith(" Pause and Shift+Pause", section.Texts.HotkeysReset, StringComparison.Ordinal);
    Assert.EndsWith(
      " Pause и Shift+Pause", InterfaceTexts.For(InterfaceLanguage.Russian).HotkeysReset, StringComparison.Ordinal);
  }

  [Theory]
  [InlineData("Alt+Shift+Space", "Alt+Shift+Space", "Alt+Shift+Пробел")]
  [InlineData("Ctrl+Up", "Ctrl+Up Arrow", "Ctrl+Стрелка вверх")]
  [InlineData("Ctrl+Digit1", "Ctrl+1", "Ctrl+1")]
  [InlineData("Ctrl+Numpad7", "Ctrl+Num 7", "Ctrl+Num 7")]
  [InlineData("Alt+NumpadDivide", "Alt+Num /", "Alt+Num /")]
  [InlineData("ScrollLock", "Scroll Lock", "Scroll Lock")]
  [Trait("Requirement", "FR-36")]
  [Trait("Requirement", "FR-81")]
  public void Describe_Hotkey_IsNamedInTheLanguageOfTheInterface(string text, string english, string russian)
  {
    Assert.True(Hotkey.TryParse(text, out var hotkey, out _));

    Assert.Equal(english, hotkey.Describe(InterfaceTexts.For(InterfaceLanguage.English)));
    Assert.Equal(russian, hotkey.Describe(InterfaceTexts.For(InterfaceLanguage.Russian)));
  }

  private (string Word, string Selection) GetSaved() =>
    (_desk.Saved.Hotkeys.ConvertWord.ToText(), _desk.Saved.Hotkeys.ConvertSelection.ToText());
}
