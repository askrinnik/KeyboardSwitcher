using System.ComponentModel;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Tray;

/// <summary>What the menu of the tray icon shows and does (FR-75). It belongs to the thread of the windows.</summary>
/// <param name="change"><see cref="Running.SwitcherProgram.ChangeSettings"/>. It writes a file, so it runs elsewhere.</param>
/// <param name="onError">Gets an error of a change. The program goes on.</param>
/// <param name="exit">Ends the program.</param>
/// <param name="openSettings">Opens the settings window. Without it the menu has no such item.</param>
internal sealed class TrayMenuModel(
  Func<Func<AppSettings, AppSettings>, SettingsSaveError?> change,
  Action<Exception> onError,
  Action exit,
  Action? openSettings = null) : INotifyPropertyChanged
{
  private AppSettings _settings = AppSettings.Default;
  private bool _isAutoCorrectionOn = AppSettings.Default.IsAutoCorrectionOn;
  private bool _isSoundOn = AppSettings.Default.Sounds.IsOn;
  private int _runningChanges;

  public event PropertyChangedEventHandler? PropertyChanged;

  public InterfaceTexts Texts => InterfaceTexts.For(_settings.InterfaceLanguage);

  /// <summary>The hotkeys work in both states (FR-76).</summary>
  public bool IsAutoCorrectionOn
  {
    get => _isAutoCorrectionOn;
    set
    {
      _isAutoCorrectionOn = value;
      StartChange(settings => settings with { IsAutoCorrectionOn = value });
    }
  }

  /// <summary>The switch for all sounds (FR-91).</summary>
  public bool IsSoundOn
  {
    get => _isSoundOn;
    set
    {
      _isSoundOn = value;
      StartChange(settings => settings with { Sounds = settings.Sounds with { IsOn = value } });
    }
  }

  public bool HasSettingsWindow => openSettings is not null;

  /// <summary>The last change of the settings. It never fails.</summary>
  internal Task LastChange { get; private set; } = Task.CompletedTask;

  /// <summary>Follows the settings, also if something else changed them.</summary>
  public void Show(AppSettings settings)
  {
    _settings = settings;

    // Meanwhile the choice of the user is newer than all settings that arrive.
    if (_runningChanges == 0)
    {
      _isAutoCorrectionOn = settings.IsAutoCorrectionOn;
      _isSoundOn = settings.Sounds.IsOn;
    }

    // An empty name stands for all properties.
    PropertyChanged?.Invoke(this, new(""));
  }

  public void OpenSettings() => openSettings?.Invoke();

  public void Exit() => exit();

  private void StartChange(Func<AppSettings, AppSettings> getNew) => LastChange = ChangeAsync(LastChange, getNew);

  private async Task ChangeAsync(Task before, Func<AppSettings, AppSettings> getNew)
  {
    _runningChanges++;
    AppSettings? changed = null;
    try
    {
      // One after the other, so that the last click counts.
      await before;
      await Task.Run(() => change(settings => changed = getNew(settings)));
    }
    catch (Exception exception)
    {
      onError(exception);
    }

    _runningChanges--;
    Show(changed ?? _settings);
  }
}
