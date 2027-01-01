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

  public string GeneralCorrection => Get();

  public string GeneralAutoCorrectionHint => Get();

  public string GeneralLetterCase => Get();

  public string GeneralLetterCaseHint => Get();

  public string GeneralLanguage => Get();

  public string GeneralLanguageOfWindows => Get();

  public string GeneralStart => Get();

  public string GeneralAutostart => Get();

  public string GeneralAutostartHint => Get();

  public string GeneralAbout => Get();

  public string GeneralRepository => Get();

  public string AutostartBlocked => Get();

  public string AutostartOpenPage => Get();

  public string AutostartRefused => Get();

  public string AutostartTemporaryFolder => Get();

  public string AutostartOtherCopy => Get();

  public string AutostartRemovableDisk => Get();

  public string LayoutsName => Get();

  public string LayoutsRussian => Get();

  public string LayoutsEnglish => Get();

  public string LayoutsNotInstalled => Get();

  public string LayoutsNone => Get();

  public string LayoutsChoose => Get();

  public string LayoutsInWindows => Get();

  public string LayoutsHint => Get();

  public string LayoutsOpenPage => Get();

  public string HotkeysName => Get();

  public string HotkeysWord => Get();

  public string HotkeysWordHint => Get();

  public string HotkeysSelection => Get();

  public string HotkeysSelectionHint => Get();

  public string HotkeysPress => Get();

  public string HotkeysPrompt => Get();

  public string HotkeysUnknownKey => Get();

  public string HotkeysDefault => Get();

  public string HotkeysHint => Get();

  public string HotkeysReset => Get();

  public string ProgramsName => Get();

  public string ProgramsAdd => Get();

  public string ProgramsAddHint => Get();

  public string ProgramsAddButton => Get();

  public string ProgramsShowRunning => Get();

  public string ProgramsReading => Get();

  public string ProgramsNoHit => Get();

  public string ProgramsRunning => Get();

  public string ProgramsNoRunning => Get();

  public string ProgramsRunningFailed => Get();

  public string ProgramsNameEmpty => Get();

  public string ProgramsNameInvalid => Get();

  public string ProgramsNameShortcut => Get();

  public string ProgramsNameOwn => Get();

  public string ProgramsList => Get();

  public string ProgramsListHint => Get();

  public string ProgramsBuiltIn => Get();

  public string ProgramsBuiltInChanged => Get();

  public string ProgramsOwn => Get();

  public string ProgramsConsole => Get();

  public string ProgramsMode => Get();

  public string ProgramsNormal => Get();

  public string ProgramsNormalHint => Get();

  public string ProgramsCareful => Get();

  public string ProgramsCarefulHint => Get();

  public string ProgramsManualOnly => Get();

  public string ProgramsManualOnlyHint => Get();

  public string ProgramsOff => Get();

  public string ProgramsOffHint => Get();

  public string ProgramsTerminal => Get();

  public string ProgramsProblems => Get();

  public string ProgramsText => Get();

  public string ProgramsUnicode => Get();

  public string ProgramsUnicodeHint => Get();

  public string ProgramsKeyCodes => Get();

  public string ProgramsKeyCodesHint => Get();

  public string ProgramsDelay => Get();

  public string ProgramsDelayHint => Get();

  public string ProgramsNoDelay => Get();

  public string ProgramsLayout => Get();

  public string ProgramsRequest => Get();

  public string ProgramsRequestHint => Get();

  public string ProgramsShortcut => Get();

  public string ProgramsShortcutHint => Get();

  public string ProgramsReset => Get();

  public string ProgramsRemove => Get();

  public string RulesName => Get();

  public string RulesList => Get();

  public string RulesListHint => Get();

  public string RulesNew => Get();

  public string RulesSearch => Get();

  public string RulesEmpty => Get();

  public string RulesEmptyHint => Get();

  public string RulesNothingFound => Get();

  public string RulesNothingFoundHint => Get();

  public string RulesNoneSelected => Get();

  public string RulesWord => Get();

  public string RulesWordHint => Get();

  public string RulesNewWordHint => Get();

  public string RulesAction => Get();

  public string RulesKeep => Get();

  public string RulesKeepHint => Get();

  public string RulesVariant => Get();

  public string RulesVariantHint => Get();

  public string RulesMatch => Get();

  public string RulesWholeWord => Get();

  public string RulesWholeWordHint => Get();

  public string RulesStart => Get();

  public string RulesStartHint => Get();

  public string RulesAnyPart => Get();

  public string RulesAnyPartHint => Get();

  public string RulesOnlyWholeWord => Get();

  public string RulesCase => Get();

  public string RulesCaseHint => Get();

  public string RulesExactCase => Get();

  public string RulesAnyCase => Get();

  public string RulesNotUsed => Get();

  public string RulesAdd => Get();

  public string RulesCancel => Get();

  public string RulesDiscard => Get();

  public string RulesRemove => Get();

  public string RulesSameKeys => Get();

  public string RulesOldStays => Get();

  public string RulesFinishLater => Get();

  public string RulesWordEmpty => Get();

  public string RulesWordSpaces => Get();

  public string RulesOneLanguage => Get();

  public string RulesCannotMatch => Get();

  public string SoundsName => Get();

  public string SoundsAll => Get();

  public string SoundsHint => Get();

  public string SoundsAutoCorrection => Get();

  public string SoundsAutoCorrectionHint => Get();

  public string SoundsHotkey => Get();

  public string SoundsHotkeyHint => Get();

  public string SoundsOwn => Get();

  public string SoundsTry => Get();

  public string SoundsChoose => Get();

  public string SoundsReset => Get();

  public string SoundsFileType => Get();

  public string SoundsNotFound => Get();

  public string SoundsNotReadable => Get();

  public string SoundsOnNetwork => Get();

  public string SoundsDamaged => Get();

  public string SoundsUnknownFormat => Get();

  public string SoundsNotPlayed => Get();

  public string SoundsOwnMissing => Get();

  public string StatisticsName => Get();

  public string StatisticsPeriod => Get();

  public string StatisticsWeek => Get();

  public string StatisticsMonth => Get();

  public string StatisticsAutomatic => Get();

  public string StatisticsAccuracy => Get();

  public string StatisticsManual => Get();

  public string StatisticsChart => Get();

  public string StatisticsCollection => Get();

  public string StatisticsOn => Get();

  public string StatisticsOnHint => Get();

  public string StatisticsDelete => Get();

  public string StatisticsDeleteQuestion => Get();

  public string StatisticsDeleteYes => Get();

  public string StatisticsDeleteNo => Get();

  public string StatisticsNotDeleted => Get();

  public string StatisticsDamaged => Get();

  public string StatisticsNewerVersion => Get();

  public string StatisticsNoAccess => Get();

  public string DiagnosticsName => Get();

  public string DiagnosticsLogTitle => Get();

  public string DiagnosticsLog => Get();

  public string DiagnosticsLogHint => Get();

  public string DiagnosticsLevel => Get();

  public string DiagnosticsErrors => Get();

  public string DiagnosticsErrorsHint => Get();

  public string DiagnosticsWarnings => Get();

  public string DiagnosticsWarningsHint => Get();

  public string DiagnosticsEverything => Get();

  public string DiagnosticsEverythingHint => Get();

  public string DiagnosticsFiles => Get();

  public string DiagnosticsDays => Get();

  public string DiagnosticsDaysHint => Get();

  public string DiagnosticsSize => Get();

  public string DiagnosticsOpenFolder => Get();

  public string DiagnosticsNoFolder => Get();

  public string DiagnosticsFolderFailed => Get();

  public string DiagnosticsTelemetryTitle => Get();

  public string DiagnosticsTelemetry => Get();

  public string DiagnosticsTelemetryHint => Get();

  public string DiagnosticsAddress => Get();

  public string DiagnosticsAddressHint => Get();

  public string DiagnosticsAddressScheme => Get();

  public string DiagnosticsAddressNotLocal => Get();

  public string DiagnosticsAddressPort => Get();

  public string DiagnosticsProcessNames => Get();

  public string DiagnosticsProcessNamesHint => Get();

  public string OfferText => Get();

  public string OfferConflictText => Get();

  public string OfferAdd => Get();

  public string OfferOpenRule => Get();

  public string OfferDecline => Get();

  public string MessageClose => Get();

  public string MessageMenuHint => Get();

  public string MenuRemoveMessage => Get();

  public string ProblemSettingsNotLoaded => Get();

  public string ProblemSettingsNotLoadedText => Get();

  public string ProblemSettingsIncomplete => Get();

  public string ProblemSettingsIncompleteText => Get();

  public string ProblemSettingsNotSaved => Get();

  public string ProblemSettingsNotSavedText => Get();

  public string ProblemDataNotLoaded => Get();

  public string ProblemDataNotLoadedText => Get();

  public string ProblemLayoutNotChosen => Get();

  public string ProblemLayoutNotChosenText => Get();

  public string ProblemLayoutRemoved => Get();

  public string ProblemLayoutRemovedText => Get();

  public string ProblemRulesInConflict => Get();

  public string ProblemRulesInConflictText => Get();

  public string ProblemHookNotInstalled => Get();

  public string ProblemHookNotInstalledText => Get();

  public string ProblemPuntoSwitcher => Get();

  public string ProblemPuntoSwitcherText => Get();

  public string ProblemOpenSettings => Get();

  public string ProblemOpenLayouts => Get();

  public string ProblemOpenRules => Get();

  public string KeySpace => Get();

  public string KeyLeft => Get();

  public string KeyUp => Get();

  public string KeyRight => Get();

  public string KeyDown => Get();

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

  public string GeneralVersion(string version) => string.Format(Culture, Get(), version);

  public string LayoutsMissingName(string name) => string.Format(Culture, Get(), name);

  public string HotkeysNeedsModifier(string hotkey) => string.Format(Culture, Get(), hotkey);

  public string HotkeysReserved(string hotkey) => string.Format(Culture, Get(), hotkey);

  public string HotkeysTypesCharacter(string hotkey) => string.Format(Culture, Get(), hotkey);

  public string HotkeysUsedTwice(string hotkey) => string.Format(Culture, Get(), hotkey);

  public string HotkeysUsedByPrograms(string hotkey) => string.Format(Culture, Get(), hotkey);

  public string ProgramsFound(int count) => string.Format(Culture, Get(), count);

  public string ProgramsNameTwice(string name) => string.Format(Culture, Get(), name);

  public string ProgramsAdded(string name) => string.Format(Culture, Get(), name);

  public string ProgramsTerminalHint(string hotkey) => string.Format(Culture, Get(), hotkey);

  public string ProgramsDelayTime(int milliseconds) => string.Format(Culture, Get(), milliseconds);

  public string RulesNotUsedHint(string word) => string.Format(Culture, Get(), word);

  public string RulesAdded(string word) => string.Format(Culture, Get(), word);

  public string RulesShowOther(string word) => string.Format(Culture, Get(), word);

  public string RulesDuplicate(string word) => string.Format(Culture, Get(), word);

  public string RulesContradiction(string word, string other) => string.Format(Culture, Get(), word, other);

  public string RulesChangeLost(string word) => string.Format(Culture, Get(), word);

  public string RulesNewLost(string word) => string.Format(Culture, Get(), word);

  public string RulesWordLong(int length) => string.Format(Culture, Get(), length);

  public string SoundsFile(string name) => string.Format(Culture, Get(), name);

  public string SoundsRefused(string name, string reason) => string.Format(Culture, Get(), name, reason);

  public string SoundsFallback(string reason) => string.Format(Culture, Get(), reason);

  public string SoundsTooLarge(int megabytes) => string.Format(Culture, Get(), megabytes);

  public string SoundsTooLong(int seconds) => string.Format(Culture, Get(), seconds);

  public string StatisticsTotal(long count) => string.Format(Culture, Get(), count);

  public string StatisticsPercent(int percent) => string.Format(Culture, Get(), percent);

  public string StatisticsUndone(long count) => string.Format(Culture, Get(), count);

  public string StatisticsManualParts(long words, long selections) => string.Format(Culture, Get(), words, selections);

  public string StatisticsLayout(
    long count, long toRussian, long toEnglish) =>
    string.Format(Culture, Get(), count, toRussian, toEnglish);

  public string StatisticsLetterCase(long count) => string.Format(Culture, Get(), count);

  public string StatisticsRule(long count) => string.Format(Culture, Get(), count);

  public string StatisticsLargestDay(long count) => string.Format(Culture, Get(), count);

  public string StatisticsDayText(
    string day, long automatic, long layout, long letterCase, long rules, long undone, long manual) =>
    string.Format(Culture, Get(), day, automatic, layout, letterCase, rules, undone, manual);

  public string DiagnosticsSizeHint(int files) => string.Format(Culture, Get(), files);

  public string DiagnosticsAddressStays(string address) => string.Format(Culture, Get(), address);

  public string DiagnosticsAddressRestore(string address) => string.Format(Culture, Get(), address);

  public string OfferTitle(string word) => string.Format(Culture, Get(), word);

  public string OfferConflictTitle(string word, string other) => string.Format(Culture, Get(), word, other);

  public string MenuKeepWord(string word) => string.Format(Culture, Get(), word);

  public string ProblemOthers(int count) => string.Format(Culture, Get(), count);

  public string KeyNumpad(string key) => string.Format(Culture, Get(), key);

  // The name of a missing text is better than an error in the interface.
  private string Get([CallerMemberName] string name = "") => Resources.GetString(name, Culture) ?? name;
}
