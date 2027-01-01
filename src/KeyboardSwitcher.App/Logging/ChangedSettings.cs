using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Logging;

/// <summary>
/// The parts of <see cref="AppSettings"/> that differ, with the same names. The log gets the names and no values, because
/// rules and applications belong to the user (SEC-3).
/// </summary>
[Flags]
internal enum ChangedSettings
{
  None = 0,
  InterfaceLanguage = 1,
  IsAutoCorrectionOn = 2,
  IsLetterCaseCorrectionOn = 4,
  Layouts = 8,
  Hotkeys = 16,
  Applications = 32,
  WordRules = 64,
  Sounds = 128,
  Log = 256,
  Telemetry = 512,
  Window = 1024,
  IsStatisticsOn = 2048,
}
