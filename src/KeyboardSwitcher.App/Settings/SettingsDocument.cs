using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Settings;

/// <summary>
/// The structure of <c>settings.json</c>. The names of the properties are the names in the file, so a renamed property
/// needs a new schema version.
/// </summary>
internal sealed record SettingsDocument(
  int SchemaVersion,
  InterfaceLanguage InterfaceLanguage,
  bool IsAutoCorrectionOn,
  bool IsLetterCaseCorrectionOn,
  LayoutsSection Layouts,
  HotkeysSection Hotkeys,
  IReadOnlyList<ApplicationSection> Applications,
  IReadOnlyList<string> RemovedApplications,
  IReadOnlyList<WordRuleSection> WordRules,
  SoundsSection Sounds,
  LogSection Log,
  TelemetrySection Telemetry,
  bool IsStatisticsOn,
  WindowSection Window);

internal sealed record LayoutsSection(string? Russian, string? English);

internal sealed record HotkeysSection(string ConvertWord, string ConvertSelection);

internal sealed record ApplicationSection(
  string ProcessName,
  ApplicationMode Mode,
  bool IsTerminal,
  bool IsSelectionHotkeyOn,
  TextInputMethod TextInput,
  int TextDelayMilliseconds,
  LayoutSwitchMethod LayoutSwitch);

internal sealed record WordRuleSection(string Text, WordRuleAction Action, WordRuleMatch Match, bool IsCaseSensitive);

internal sealed record SoundsSection(bool IsOn, SoundEventSection AutoCorrection, SoundEventSection Hotkey);

internal sealed record SoundEventSection(bool IsOn, string? File);

internal sealed record LogSection(bool IsOn, LogSeverity Level, int DaysToKeep, int FileSizeLimitMegabytes);

internal sealed record WindowSection(int Width, int Height, bool IsMaximized);

internal sealed record TelemetrySection(bool IsOn, string Address, bool AreProcessNamesAllowed);
