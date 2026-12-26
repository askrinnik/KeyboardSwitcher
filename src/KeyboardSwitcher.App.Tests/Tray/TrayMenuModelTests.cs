using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Tests;

namespace KeyboardSwitcher.App.Tests.Tray;

public sealed class TrayMenuModelTests
{
  private readonly List<Exception> _errors = [];
  private AppSettings _settings = AppSettings.Default;

  [Fact]
  [Trait("Requirement", "FR-75")]
  [Trait("Requirement", "FR-76")]
  public async Task IsAutoCorrectionOn_TurnedOff_ChangesOnlyThisSetting()
  {
    var model = Create();

    model.IsAutoCorrectionOn = false;
    await model.LastChange;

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
    model.Show(_settings);

    model.IsSoundOn = false;
    await model.LastChange;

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

    model.Show(new()
    {
      IsAutoCorrectionOn = false,
      Sounds = new() { IsOn = false },
      InterfaceLanguage = InterfaceLanguage.Russian,
    });

    Assert.Equal((false, false, "Автоисправление"), (model.IsAutoCorrectionOn, model.IsSoundOn, model.Texts.MenuAutoCorrection));
    Assert.Equal("", Assert.Single(changes));
  }

  /// <summary>The disk is slow, and meanwhile a change of the program itself arrives.</summary>
  [Fact]
  [Trait("Requirement", "FR-75")]
  public async Task IsAutoCorrectionOn_SeveralClicksWhileSaving_WaitsNotAndTheLastCounts()
  {
    using var isDiskReady = new ManualResetEventSlim();
    var model = Create(() => Assert.True(isDiskReady.Wait(Guard.Time)));

    model.IsAutoCorrectionOn = false;
    model.IsAutoCorrectionOn = true;
    model.IsAutoCorrectionOn = false;
    model.Show(AppSettings.Default);
    Assert.False(model.IsAutoCorrectionOn);

    isDiskReady.Set();
    await model.LastChange;

    Assert.Equal((false, false), (_settings.IsAutoCorrectionOn, model.IsAutoCorrectionOn));
    Assert.Empty(_errors);
  }

  [Fact]
  [Trait("Requirement", "FR-75")]
  public async Task IsAutoCorrectionOn_ChangeFails_ReportsAndShowsTheRealSetting()
  {
    var model = Create(() => throw new InvalidOperationException());

    model.IsAutoCorrectionOn = false;
    await model.LastChange;

    Assert.True(model.IsAutoCorrectionOn);
    Assert.IsType<InvalidOperationException>(Assert.Single(_errors));
  }

  private TrayMenuModel Create(Action? beforeChange = null) => new(
    change =>
    {
      beforeChange?.Invoke();
      _settings = change(_settings);
      return null;
    },
    _errors.Add,
    () => { });
}
