using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Tests.Tray;

public sealed class TrayMenuModelTests
{
  private readonly SettingsChanges _changes;
  private AppSettings _settings = AppSettings.Default;

  public TrayMenuModelTests() => _changes = new(
    change =>
    {
      _settings = change(_settings);
      return null;
    },
    error => throw error);

  [Fact]
  [Trait("Requirement", "FR-75")]
  [Trait("Requirement", "FR-76")]
  public async Task IsAutoCorrectionOn_TurnedOff_ChangesOnlyThisSetting()
  {
    var model = Create();

    model.IsAutoCorrectionOn = false;
    await _changes.LastChange;

    Assert.False(model.IsAutoCorrectionOn);
    Assert.Equal(AppSettings.Default with { IsAutoCorrectionOn = false }, _settings);
  }

  [Fact]
  [Trait("Requirement", "FR-75")]
  [Trait("Requirement", "FR-91")]
  public async Task IsSoundOn_TurnedOff_KeepsTheSwitchesOfTheSounds()
  {
    _settings = _settings with { Sounds = new() { Hotkey = new(IsOn: false) } };
    var model = Create();
    _changes.Show(_settings);

    model.IsSoundOn = false;
    await _changes.LastChange;

    Assert.False(model.IsSoundOn);
    Assert.Equal(new SoundSettings { IsOn = false, Hotkey = new(IsOn: false) }, _settings.Sounds);
  }

  [Fact]
  [Trait("Requirement", "FR-75")]
  [Trait("Requirement", "FR-81")]
  [Trait("Requirement", "FR-84")]
  public void Show_ChangeElsewhere_ChangesMarksAndLanguage()
  {
    var model = Create();
    var changes = new List<string?>();
    model.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

    _changes.Show(new()
    {
      IsAutoCorrectionOn = false,
      Sounds = new() { IsOn = false },
      InterfaceLanguage = InterfaceLanguage.Russian,
    });

    Assert.Equal((false, false, "Автоисправление"), (model.IsAutoCorrectionOn, model.IsSoundOn, model.Texts.MenuAutoCorrection));
    Assert.Equal("", Assert.Single(changes));
  }

  [Fact]
  [Trait("Requirement", "FR-75")]
  public void OpenSettings_AndExit_CallTheProgram()
  {
    var calls = new List<string>();
    var model = new TrayMenuModel(_changes, () => calls.Add("settings"), () => calls.Add("exit"));

    model.OpenSettings();
    model.Exit();

    Assert.Equal(["settings", "exit"], calls);
  }

  private TrayMenuModel Create() => new(_changes, () => { }, () => { });
}
