using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Tests;

namespace KeyboardSwitcher.App.Tests.Settings;

public sealed class SettingsChangesTests
{
  private readonly List<Exception> _errors = [];
  private AppSettings _saved = AppSettings.Default;
  private SettingsSaveError? _saveError;

  /// <summary>The disk is slow, and meanwhile a change of the program itself arrives.</summary>
  [Fact]
  [Trait("Requirement", "FR-75")]
  [Trait("Requirement", "FR-84")]
  public async Task Apply_SeveralClicksWhileSaving_WaitsNotAndTheLastCounts()
  {
    using var isDiskReady = new ManualResetEventSlim();
    var changes = Create(() => Assert.True(isDiskReady.Wait(Guard.Time)));

    SetAutoCorrection(changes, false);
    SetAutoCorrection(changes, true);
    SetAutoCorrection(changes, false);
    changes.Show(AppSettings.Default);
    Assert.False(changes.Settings.IsAutoCorrectionOn);

    isDiskReady.Set();
    await changes.LastChange;

    Assert.Equal((false, false), (_saved.IsAutoCorrectionOn, changes.Settings.IsAutoCorrectionOn));
    Assert.Empty(_errors);
  }

  [Fact]
  [Trait("Requirement", "FR-85")]
  public async Task Apply_QuietChangeIsNotSaved_ShowsNoErrorButKeepsAnOlderOne()
  {
    var changes = Create();
    _saveError = SettingsSaveError.WriteFailed;
    changes.Apply(settings => settings with { Window = new() { Width = 700 } }, isQuiet: true);
    await changes.LastChange;
    Assert.Equal((700, null), (changes.Settings.Window.Width, changes.SaveError));

    SetAutoCorrection(changes, false);
    changes.Apply(settings => settings with { Window = new() { Width = 800 } }, isQuiet: true);
    await changes.LastChange;
    Assert.Equal(SettingsSaveError.WriteFailed, changes.SaveError);
  }

  /// <summary>At the end the thread of the windows waits, so the work may not need it.</summary>
  [Fact]
  [Trait("Requirement", "FR-85")]
  public void Saving_ThreadOfTheWindowsWaits_EndsWithAllChanges() => InterfaceThread.Run(() =>
  {
    var changes = Create();
    SetAutoCorrection(changes, false);
    changes.Apply(settings => settings with { Window = new() { Width = 700 } }, isQuiet: true);

    Assert.True(changes.Saving.Wait(Guard.Time));

    Assert.Equal((false, 700), (_saved.IsAutoCorrectionOn, _saved.Window.Width));
    ViewPicture.WaitFor(changes.LastChange);
  });

  [Fact]
  [Trait("Requirement", "FR-84")]
  public async Task Apply_ProgramHasNewerSettings_KeepsThem()
  {
    var changes = Create();
    _saved = _saved with { IsLetterCaseCorrectionOn = false };

    SetAutoCorrection(changes, false);
    await changes.LastChange;

    Assert.Equal(AppSettings.Default with { IsAutoCorrectionOn = false, IsLetterCaseCorrectionOn = false }, _saved);
    Assert.Equal(_saved, changes.Settings);
  }

  [Fact]
  [Trait("Requirement", "FR-84")]
  public async Task Apply_ChangeFails_ReportsAndShowsTheRealSetting()
  {
    var changes = Create(() => throw new InvalidOperationException());

    SetAutoCorrection(changes, false);
    await changes.LastChange;

    Assert.True(changes.Settings.IsAutoCorrectionOn);
    Assert.IsType<InvalidOperationException>(Assert.Single(_errors));
  }

  [Fact]
  [Trait("Requirement", "FR-84")]
  [Trait("Requirement", "CFG-1")]
  public async Task Apply_NotSaved_KeepsTheErrorUntilAChangeIsSaved()
  {
    var changes = Create();
    _saveError = SettingsSaveError.NoWriteAccess;
    SetAutoCorrection(changes, false);
    await changes.LastChange;
    Assert.Equal((SettingsSaveError.NoWriteAccess, false), (changes.SaveError!.Value, changes.Settings.IsAutoCorrectionOn));

    // The program writes nothing if nothing changes, so this is no success.
    _saveError = null;
    SetAutoCorrection(changes, false);
    await changes.LastChange;
    Assert.Equal(SettingsSaveError.NoWriteAccess, changes.SaveError);

    SetAutoCorrection(changes, true);
    await changes.LastChange;
    Assert.Null(changes.SaveError);
  }

  private static void SetAutoCorrection(SettingsChanges changes, bool isOn) =>
    changes.Apply(settings => settings with { IsAutoCorrectionOn = isOn });

  private SettingsChanges Create(Action? beforeChange = null) => new(
    change =>
    {
      beforeChange?.Invoke();
      _saved = change(_saved);
      return _saveError;
    },
    _errors.Add);
}
