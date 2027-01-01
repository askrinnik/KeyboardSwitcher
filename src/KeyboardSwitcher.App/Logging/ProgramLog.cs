using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Sounds;
using KeyboardSwitcher.App.Statistics;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Replacement;
using KeyboardSwitcher.Windows.Startup;
using Microsoft.Extensions.Logging;

namespace KeyboardSwitcher.App.Logging;

/// <summary>Turns the events of the program into log entries. The methods can be called on any thread.</summary>
/// <remarks>
/// <code>
/// Level    Entries
/// Error    unhandled errors, settings not saved, failures that stop a function or lose keys
/// Warning  other problems, damaged settings, correction without the expected result, hook installed again
/// Info     start, stop, menu, changed settings, working layouts, every other correction
/// </code>
/// Decisions about words, resets of the buffer and changes of the focus are not logged: they come with normal typing, and
/// their times would tell about it. The metrics count them.
/// </remarks>
/// <param name="logger">The logger, for example of <see cref="LogFiles"/>.</param>
/// <param name="time">The clock for the limit of repeated problems.</param>
public sealed class ProgramLog(ILogger logger, TimeProvider time)
  : ICorrectionEvents, IInputEvents, IFocusEvents, IReplacementEvents
{
  // The other obstacles come and go with the active window.
  private const AutoCorrectionObstacles LastingObstacles =
    AutoCorrectionObstacles.MissingLayout | AutoCorrectionObstacles.MissingData;

  // A damaged list can have thousands of wrong entries.
  private const int MaxSettingsProblems = 20;

  private readonly ProblemLimiter _limiter = new(time);

  // Only the input thread uses it.
  private AutoCorrectionObstacles _obstacles;

  /// <summary>Logs the versions of the program, of Windows and of .NET.</summary>
  public void OnStarted() => logger.Started(
    typeof(ProgramLog).Assembly.GetName().Version, Environment.OSVersion.Version, Environment.Version);

  /// <summary>Logs how long the program needed until it got the keys.</summary>
  public void OnHookInstalled(TimeSpan sinceProcessStart) =>
    logger.HookInstalled((long)sinceProcessStart.TotalMilliseconds);

  /// <summary>Logs when the first menu can open without a delay.</summary>
  public void OnMenuPrepared(TimeSpan sinceProcessStart) =>
    logger.MenuPrepared((long)sinceProcessStart.TotalMilliseconds);

  internal void OnMenuOpened(MenuOpening opening) => logger.MenuOpened(
    (long)opening.Total.TotalMilliseconds,
    (long)opening.Menu.TotalMilliseconds,
    (long)opening.Window.TotalMilliseconds,
    (long)opening.Foreground.TotalMilliseconds,
    (long)opening.Popup.TotalMilliseconds,
    (long)opening.Compilation.TotalMilliseconds,
    (long)opening.Collection.TotalMilliseconds);

  /// <summary>Logs the normal end of the program.</summary>
  public void OnStopped() => logger.Stopped();

  /// <summary>Logs that a thread did not end in time at the end of the program.</summary>
  public void OnStopIncomplete() => logger.StopIncomplete();

  /// <summary>Logs that Punto Switcher runs at the same time.</summary>
  public void OnPuntoSwitcherFound() => logger.PuntoSwitcherFound();

  /// <summary>Logs that a data file is missing or damaged. The message of the error is left out, because it has the path.</summary>
  public void OnDataNotLoaded(Language language, Type errorType) =>
    logger.DataNotLoaded(language, ErrorDetails.Of(errorType));

  /// <summary>Logs how many word rules are left out.</summary>
  public void OnRulesInConflict(int count) => logger.RulesInConflict(count);

  /// <summary>Logs the result of the loading, and the first problems if a part of the file could not be used.</summary>
  public void OnSettingsLoaded(SettingsLoadResult result)
  {
    ArgumentNullException.ThrowIfNull(result);

    if (result.Problems.Count == 0 && result.Status is SettingsLoadStatus.Loaded or SettingsLoadStatus.NoFile)
    {
      logger.SettingsLoaded(result.Status);
      return;
    }

    logger.SettingsIncomplete(result.Status, result.Problems.Count);
    foreach (var problem in result.Problems.Take(MaxSettingsProblems))
    {
      logger.SettingNotUsed(problem);
    }
  }

  /// <summary>Logs which parts of the settings changed, without their values.</summary>
  public void OnSettingsChanged(AppSettings before, AppSettings after)
  {
    ArgumentNullException.ThrowIfNull(before);
    ArgumentNullException.ThrowIfNull(after);

    var changed = Compare(before, after);
    if (changed != ChangedSettings.None)
    {
      logger.SettingsChanged(changed);
    }
  }

  /// <summary>Logs why the settings file could not be written.</summary>
  public void OnSettingsNotSaved(SettingsSaveError error) => logger.SettingsNotSaved(error);

  /// <summary>Logs a new path of the autostart, without the path.</summary>
  public void OnAutostartChecked(AutostartCorrection correction)
  {
    switch (correction)
    {
      case AutostartCorrection.Corrected:
        logger.AutostartCorrected();
        break;
      case AutostartCorrection.Failed:
        logger.AutostartNotCorrected();
        break;
    }
  }

  /// <summary>Logs an error that no code handled, without its message.</summary>
  public void OnUnhandledError(ErrorOrigin origin, Exception exception)
  {
    ArgumentNullException.ThrowIfNull(exception);

    if (logger.IsEnabled(LogLevel.Error))
    {
      logger.UnhandledError(origin, ErrorDetails.Of(exception));
    }
  }

  /// <inheritdoc />
  public void OnDecision(DecisionReport report)
  {
  }

  /// <inheritdoc />
  public void OnCorrection(CorrectionReport report)
  {
    var level = report.Outcome.IsProblem() ? LogLevel.Warning : LogLevel.Information;
    var direction = new Direction(report.From, report.To);
    var milliseconds = (long)report.Duration.TotalMilliseconds;
    if (report.Kind == CorrectionKind.Automatic)
    {
      logger.AutomaticCorrection(
        level,
        report.Kind,
        report.Outcome,
        direction,
        report.Reason,
        report.Moment,
        report.Mode,
        milliseconds);
    }
    else
    {
      logger.ManualCorrection(
        level, report.Kind, report.Outcome, direction, report.Mode, milliseconds);
    }
  }

  /// <inheritdoc />
  public void OnBufferReset(BufferResetReason reason)
  {
  }

  /// <inheritdoc />
  public void OnObstaclesChanged(AutoCorrectionObstacles obstacles)
  {
    var lasting = obstacles & LastingObstacles;
    if (lasting == _obstacles)
    {
      return;
    }

    _obstacles = lasting;
    if (lasting == AutoCorrectionObstacles.None)
    {
      logger.CorrectionPossible();
    }
    else
    {
      logger.CorrectionImpossible(lasting);
    }
  }

  /// <inheritdoc />
  public void OnHookReinstalled() => logger.HookReinstalled();

  /// <inheritdoc />
  public void OnFocusMayMove()
  {
  }

  /// <inheritdoc />
  public void OnLayoutMayChange()
  {
  }

  /// <inheritdoc />
  public void OnFocusChanged(FocusSnapshot focus, LayoutReading layout)
  {
  }

  /// <inheritdoc />
  public void OnLayoutRead(LayoutReading layout)
  {
  }

  /// <inheritdoc />
  public void OnCursorFound(long question, CursorPlace place)
  {
  }

  /// <inheritdoc />
  public void OnLayoutsChanged(LayoutSnapshot layouts)
  {
    ArgumentNullException.ThrowIfNull(layouts);

    logger.WorkingLayouts(layouts.Russian.Status, layouts.English.Status);
  }

  /// <inheritdoc />
  public void OnProblem(InputProblem problem, Type? exceptionType)
  {
    var level = problem is InputProblem.HandlerFailed or InputProblem.HookNotInstalled or InputProblem.HookNotRecovering
      ? LogLevel.Error
      : LogLevel.Warning;
    if (logger.IsEnabled(level) && _limiter.TryPass(problem, exceptionType, out var hidden))
    {
      logger.Problem(level, problem, ErrorDetails.Of(exceptionType), hidden);
    }
  }

  /// <inheritdoc />
  public void OnProblem(FocusProblem problem, Type? exceptionType)
  {
    if (logger.IsEnabled(LogLevel.Warning) && _limiter.TryPass(problem, exceptionType, out var hidden))
    {
      logger.Problem(LogLevel.Warning, problem, ErrorDetails.Of(exceptionType), hidden);
    }
  }

  /// <inheritdoc />
  public void OnProblem(ReplacementProblem problem, Type? exceptionType)
  {
    var level = problem is ReplacementProblem.CapsLockStaysOn or ReplacementProblem.ClipboardNotRestored
      ? LogLevel.Warning
      : LogLevel.Error;
    if (logger.IsEnabled(level) && _limiter.TryPass(problem, exceptionType, out var hidden))
    {
      logger.Problem(level, problem, ErrorDetails.Of(exceptionType), hidden);
    }
  }

  /// <summary>Logs that a sound is missing. The caller knows the path, but it must not get here.</summary>
  public void OnSoundProblem(SoundEvent sound, SoundProblem problem) => logger.SoundNotUsed(problem, sound);

  /// <summary>Logs what is wrong with the file of the statistics, without a number from it.</summary>
  internal void OnStatisticsProblem(StatisticsProblem problem) => logger.StatisticsNotUsed(problem);

  internal static ChangedSettings Compare(AppSettings before, AppSettings after)
  {
    var changed = ChangedSettings.None;
    Check(before.InterfaceLanguage == after.InterfaceLanguage, ChangedSettings.InterfaceLanguage);
    Check(before.IsAutoCorrectionOn == after.IsAutoCorrectionOn, ChangedSettings.IsAutoCorrectionOn);
    Check(before.IsLetterCaseCorrectionOn == after.IsLetterCaseCorrectionOn, ChangedSettings.IsLetterCaseCorrectionOn);
    Check(before.Layouts == after.Layouts, ChangedSettings.Layouts);
    Check(before.Hotkeys == after.Hotkeys, ChangedSettings.Hotkeys);
    Check(
      before.Applications.Changed.SequenceEqual(after.Applications.Changed)
        && before.Applications.Removed.SequenceEqual(after.Applications.Removed),
      ChangedSettings.Applications);
    Check(before.WordRules.SequenceEqual(after.WordRules), ChangedSettings.WordRules);
    Check(before.Sounds == after.Sounds, ChangedSettings.Sounds);
    Check(before.Log == after.Log, ChangedSettings.Log);
    Check(before.Telemetry == after.Telemetry, ChangedSettings.Telemetry);
    Check(before.IsStatisticsOn == after.IsStatisticsOn, ChangedSettings.IsStatisticsOn);
    Check(before.Window == after.Window, ChangedSettings.Window);
    return changed;

    void Check(bool isSame, ChangedSettings setting) => changed |= isSame ? ChangedSettings.None : setting;
  }
}
