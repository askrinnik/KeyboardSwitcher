using System.Collections.Immutable;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.Core.Settings;

/// <summary>
/// All settings as one immutable snapshot. A change makes a new snapshot that replaces the old one as a whole, so every
/// thread can read it without a lock (NFR-3) and changes apply without a restart (FR-84).
/// </summary>
/// <remarks>Autostart is not here: the value in Windows is the only truth about it (FR-83).</remarks>
public sealed record AppSettings
{
  /// <summary>The settings of a new installation.</summary>
  public static AppSettings Default { get; } = new();

  /// <summary>The language of the windows and menus (FR-81).</summary>
  public InterfaceLanguage InterfaceLanguage { get; init; } = InterfaceLanguage.Automatic;

  /// <summary>The switch in the tray menu. The hotkeys work in both states (FR-76).</summary>
  public bool IsAutoCorrectionOn { get; init; } = true;

  /// <summary>Whether accidental Caps Lock is corrected (FR-23).</summary>
  public bool IsLetterCaseCorrectionOn { get; init; } = true;

  /// <summary>The working layouts that the user chose (FR-1).</summary>
  public LayoutSettings Layouts { get; init; } = LayoutSettings.Default;

  /// <summary>The hotkeys for the last word and for the selected text (FR-36).</summary>
  public HotkeySettings Hotkeys { get; init; } = HotkeySettings.Default;

  /// <summary>How the program behaves in single applications (FR-41).</summary>
  public ApplicationProfiles Applications { get; init; } = ApplicationProfiles.Default;

  /// <summary>
  /// The rules of the user. Each one is valid, but together they can still contradict each other, because that depends on
  /// the working layouts. <see cref="WordRuleSet.CreateFromCompatible"/> uses the compatible part and reports the rest.
  /// </summary>
  public ImmutableArray<WordRule> WordRules { get; init; } = [.. WordRuleSet.DefaultRules];

  /// <summary>The sound effects (FR-90 to FR-92).</summary>
  public SoundSettings Sounds { get; init; } = SoundSettings.Default;

  /// <summary>The log files (LOG-1 to LOG-4).</summary>
  public LogSettings Log { get; init; } = LogSettings.Default;

  /// <summary>The telemetry for the developer (TEL-1).</summary>
  public TelemetrySettings Telemetry { get; init; } = TelemetrySettings.Default;

  /// <summary>Whether the corrections are counted for the section "Statistics". It is off by default (FR-113).</summary>
  public bool IsStatisticsOn { get; init; }

  /// <summary>The settings window. It changes nothing in the work of the program.</summary>
  public WindowSettings Window { get; init; } = WindowSettings.Default;
}
