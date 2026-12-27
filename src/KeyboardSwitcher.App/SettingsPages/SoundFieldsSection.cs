using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Sounds;
using KeyboardSwitcher.App.Texts;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>The section "Sounds": the switch for all sounds and the sound of each event (FR-90 to FR-92).</summary>
/// <param name="changes">The settings.</param>
/// <param name="sounds">Checks and plays the sounds.</param>
/// <param name="programFolder">The folder where relative paths start.</param>
/// <param name="chooseFile">
/// Asks the user for a file. It gets the language and the folder to begin with, or null for the usual one, and returns the full
/// path, or null.
/// </param>
/// <param name="onError">Gets an unexpected error. The program goes on.</param>
internal sealed class SoundFieldsSection(
  SettingsChanges changes,
  SoundEffects sounds,
  string programFolder,
  Func<InterfaceTexts, string?, string?> chooseFile,
  Action<Exception> onError) : SettingsSection(changes)
{
  public override string Name => Texts.SoundsName;

  public override string Icon => InterfaceIcons.Sounds;

  /// <summary>The same setting as in the menu of the tray icon (FR-75).</summary>
  public bool IsOn
  {
    get => Changes.Settings.Sounds.IsOn;
    set => Changes.Apply(settings => settings with { Sounds = settings.Sounds with { IsOn = value } });
  }

  public SoundField AutoCorrection { get; } =
    new(changes, SoundEvent.AutoCorrection, sounds, programFolder, chooseFile, onError);

  public SoundField Hotkey { get; } = new(changes, SoundEvent.Hotkey, sounds, programFolder, chooseFile, onError);

  public override void Refresh()
  {
    base.Refresh();
    AutoCorrection.Refresh();
    Hotkey.Refresh();
  }

  /// <summary>A file can be gone or back since the last visit.</summary>
  public override void OnActivated()
  {
    AutoCorrection.Check();
    Hotkey.Check();
  }
}
