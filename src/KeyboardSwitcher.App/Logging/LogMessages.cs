using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Sounds;
using KeyboardSwitcher.App.Statistics;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Replacement;
using Microsoft.Extensions.Logging;

namespace KeyboardSwitcher.App.Logging;

/// <summary>
/// All entries of the log. The parameters are numbers, enums and types that hold no text of the user. A parameter of the
/// type <see cref="string"/>, <see cref="object"/> or <see cref="Exception"/> is not allowed (SEC-2, SEC-3); a test
/// checks it.
/// </summary>
internal static partial class LogMessages
{
  [LoggerMessage(1, LogLevel.Information, "Started: version {Version}, Windows {Windows}, .NET {Runtime}")]
  public static partial void Started(this ILogger logger, Version? version, Version windows, Version runtime);

  [LoggerMessage(2, LogLevel.Information, "Stopped")]
  public static partial void Stopped(this ILogger logger);

  [LoggerMessage(3, LogLevel.Information, "Keyboard hook installed {Milliseconds} ms after the start of the process")]
  public static partial void HookInstalled(this ILogger logger, long milliseconds);

  [LoggerMessage(4, LogLevel.Warning, "Not every thread ended in time")]
  public static partial void StopIncomplete(this ILogger logger);

  [LoggerMessage(5, LogLevel.Warning, "Punto Switcher is running")]
  public static partial void PuntoSwitcherFound(this ILogger logger);

  [LoggerMessage(6, LogLevel.Information, "Menu prepared {Milliseconds} ms after the start of the process")]
  public static partial void MenuPrepared(this ILogger logger, long milliseconds);

  [LoggerMessage(
    7,
    LogLevel.Information,
    "Menu opened in {Milliseconds} ms: menu {Menu} ms, window {Window} ms, foreground {Foreground} ms, popup {Popup} ms; "
      + "in it compilation {Compilation} ms, garbage collection {Collection} ms")]
  public static partial void MenuOpened(
    this ILogger logger,
    long milliseconds,
    long menu,
    long window,
    long foreground,
    long popup,
    long compilation,
    long collection);

  [LoggerMessage(10, LogLevel.Information, "Settings: {Status}")]
  public static partial void SettingsLoaded(this ILogger logger, SettingsLoadStatus status);

  [LoggerMessage(11, LogLevel.Warning, "Settings: {Status}, values not used: {Count}")]
  public static partial void SettingsIncomplete(this ILogger logger, SettingsLoadStatus status, int count);

  [LoggerMessage(12, LogLevel.Warning, "Setting not used: {Problem}")]
  public static partial void SettingNotUsed(this ILogger logger, SettingsProblem problem);

  [LoggerMessage(13, LogLevel.Information, "Settings changed: {Settings}")]
  public static partial void SettingsChanged(this ILogger logger, ChangedSettings settings);

  [LoggerMessage(14, LogLevel.Error, "Settings not saved: {Error}")]
  public static partial void SettingsNotSaved(this ILogger logger, SettingsSaveError error);

  [LoggerMessage(15, LogLevel.Information, "Autostart has the new folder of the program")]
  public static partial void AutostartCorrected(this ILogger logger);

  [LoggerMessage(16, LogLevel.Warning, "Autostart not changed to the new folder of the program")]
  public static partial void AutostartNotCorrected(this ILogger logger);

  [LoggerMessage(17, LogLevel.Warning, "Statistics file: {Problem}")]
  public static partial void StatisticsNotUsed(this ILogger logger, StatisticsProblem problem);

  [LoggerMessage(EventId = 20, Message = "Correction {Kind}: {Outcome}, {Direction}, {Reason}, {Moment}, mode {Mode}, {Milliseconds} ms")]
  public static partial void AutomaticCorrection(
    this ILogger logger,
    LogLevel level,
    CorrectionKind kind,
    InputOutcome outcome,
    Direction direction,
    CorrectionReason? reason,
    WordMoment? moment,
    ApplicationMode mode,
    long milliseconds);

  [LoggerMessage(EventId = 21, Message = "Correction {Kind}: {Outcome}, {Direction}, mode {Mode}, {Milliseconds} ms")]
  public static partial void ManualCorrection(
    this ILogger logger,
    LogLevel level,
    CorrectionKind kind,
    InputOutcome outcome,
    Direction direction,
    ApplicationMode mode,
    long milliseconds);

  [LoggerMessage(30, LogLevel.Warning, "Automatic correction is not possible: {Obstacles}")]
  public static partial void CorrectionImpossible(this ILogger logger, AutoCorrectionObstacles obstacles);

  [LoggerMessage(31, LogLevel.Information, "Automatic correction is possible again")]
  public static partial void CorrectionPossible(this ILogger logger);

  [LoggerMessage(32, LogLevel.Information, "Working layouts: Russian {Russian}, English {English}")]
  public static partial void WorkingLayouts(this ILogger logger, WorkingLayoutStatus russian, WorkingLayoutStatus english);

  [LoggerMessage(33, LogLevel.Error, "Language data not loaded: {Language}, {Error}")]
  public static partial void DataNotLoaded(this ILogger logger, Language language, ErrorDetails error);

  [LoggerMessage(34, LogLevel.Warning, "Word rules not used because of a conflict: {Count}")]
  public static partial void RulesInConflict(this ILogger logger, int count);

  [LoggerMessage(40, LogLevel.Warning, "Keyboard hook installed again")]
  public static partial void HookReinstalled(this ILogger logger);

  [LoggerMessage(EventId = 41, Message = "Input problem {Problem}: {Error}, not logged before: {Hidden}")]
  public static partial void Problem(
    this ILogger logger, LogLevel level, InputProblem problem, ErrorDetails error, int hidden);

  [LoggerMessage(EventId = 42, Message = "Focus problem {Problem}: {Error}, not logged before: {Hidden}")]
  public static partial void Problem(
    this ILogger logger, LogLevel level, FocusProblem problem, ErrorDetails error, int hidden);

  [LoggerMessage(EventId = 43, Message = "Replacement problem {Problem}: {Error}, not logged before: {Hidden}")]
  public static partial void Problem(
    this ILogger logger, LogLevel level, ReplacementProblem problem, ErrorDetails error, int hidden);

  [LoggerMessage(44, LogLevel.Warning, "Sound problem {Problem}: {Sound}")]
  public static partial void SoundNotUsed(this ILogger logger, SoundProblem problem, SoundEvent sound);

  [LoggerMessage(50, LogLevel.Error, "Unhandled error, {Origin}: {Error}")]
  public static partial void UnhandledError(this ILogger logger, ErrorOrigin origin, ErrorDetails error);
}
