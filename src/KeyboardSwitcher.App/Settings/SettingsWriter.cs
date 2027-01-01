using System.Text.Json;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Settings;

/// <summary>Turns the settings into the content of the file.</summary>
internal static class SettingsWriter
{
  public static byte[] Write(AppSettings settings) =>
    JsonSerializer.SerializeToUtf8Bytes(ToDocument(settings), SettingsJsonContext.Instance.SettingsDocument);

  private static SettingsDocument ToDocument(AppSettings settings) => new(
    SettingsStore.SchemaVersion,
    settings.InterfaceLanguage,
    settings.IsAutoCorrectionOn,
    settings.IsLetterCaseCorrectionOn,
    new LayoutsSection(settings.Layouts.Russian?.Value, settings.Layouts.English?.Value),
    new HotkeysSection(settings.Hotkeys.ConvertWord.ToText(), settings.Hotkeys.ConvertSelection.ToText()),
    [.. settings.Applications.Changed.Select(ToSection)],
    [.. settings.Applications.Removed.Select(name => name.Value)],
    [.. settings.WordRules.Select(rule => new WordRuleSection(rule.Text, rule.Action, rule.Match, rule.IsCaseSensitive))],
    new SoundsSection(settings.Sounds.IsOn, ToSection(settings.Sounds.AutoCorrection), ToSection(settings.Sounds.Hotkey)),
    new LogSection(
      settings.Log.IsOn,
      settings.Log.Level,
      settings.Log.DaysToKeep,
      settings.Log.FileSizeLimitMegabytes),
    new TelemetrySection(
      settings.Telemetry.IsOn,
      settings.Telemetry.Address.ToString(),
      settings.Telemetry.AreProcessNamesAllowed),
    settings.IsStatisticsOn,
    new WindowSection(settings.Window.Width, settings.Window.Height, settings.Window.IsMaximized));

  private static ApplicationSection ToSection(ApplicationProfile profile) => new(
    profile.Process.Value,
    profile.Behavior.Mode,
    profile.Behavior.IsTerminal,
    profile.Behavior.IsSelectionHotkeyOn,
    profile.Behavior.TextInput,
    profile.Behavior.TextDelayMilliseconds,
    profile.Behavior.LayoutSwitch);

  private static SoundEventSection ToSection(SoundEventSettings sound) => new(sound.IsOn, sound.File?.Path);
}
