using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Texts;

/// <summary>
/// All texts of the interface in one language (FR-81). Each member has the name of its text in the resource files, and a
/// test compares them.
/// </summary>
internal sealed class InterfaceTexts
{
  internal static readonly ResourceManager Resources =
    new("KeyboardSwitcher.App.Texts.InterfaceTexts", typeof(InterfaceTexts).Assembly);

  private static readonly InterfaceTexts English = new("en");
  private static readonly InterfaceTexts Russian = new("ru");

  private InterfaceTexts(string culture) => Culture = CultureInfo.GetCultureInfo(culture);

  public CultureInfo Culture { get; }

  public string MenuName => Get();

  public string MenuAutoCorrection => Get();

  public string MenuSounds => Get();

  public string MenuSettings => Get();

  public string MenuExit => Get();

  public string TrayUnknownLayout => Get();

  public string TrayWorks => Get();

  public string TrayNoHook => Get();

  public string TrayMissingData => Get();

  public string TrayMissingLayout => Get();

  public string TrayTurnedOff => Get();

  public string TrayElevatedWindow => Get();

  public string TrayApplicationMode => Get();

  public string TrayPasswordField => Get();

  public string TrayForeignLayout => Get();

  public string SettingsTitle => Get();

  public string SettingsSections => Get();

  public string SettingsNoWriteAccess => Get();

  public string SettingsWriteFailed => Get();

  public string GeneralName => Get();

  public string GeneralAutoCorrectionHint => Get();

  public string GeneralLetterCase => Get();

  public string GeneralLetterCaseHint => Get();

  public string GeneralLanguage => Get();

  public string GeneralLanguageOfWindows => Get();

  public string GeneralAutostart => Get();

  public string GeneralAutostartHint => Get();

  public string AutostartBlocked => Get();

  public string AutostartOpenPage => Get();

  public string AutostartRefused => Get();

  public string AutostartTemporaryFolder => Get();

  public string AutostartOtherCopy => Get();

  public string AutostartRemovableDisk => Get();

  /// <summary>Returns the texts in the language of the settings.</summary>
  public static InterfaceTexts For(InterfaceLanguage language) => Choose(language, CultureInfo.CurrentUICulture);

  /// <summary>Returns the texts for a choice of the user and a language of Windows.</summary>
  /// <param name="language">The choice of the user.</param>
  /// <param name="windows">The language of Windows. All except Russian get English.</param>
  internal static InterfaceTexts Choose(InterfaceLanguage language, CultureInfo windows) => language switch
  {
    InterfaceLanguage.Russian => Russian,
    InterfaceLanguage.English => English,
    _ => windows.TwoLetterISOLanguageName == "ru" ? Russian : English,
  };

  public string TrayLayout(string name) => string.Format(Culture, Get(), name);

  public string TrayWorksNot(string reasons) => string.Format(Culture, Get(), reasons);

  // The name of a missing text is better than an error in the interface.
  private string Get([CallerMemberName] string name = "") => Resources.GetString(name, Culture) ?? name;
}
