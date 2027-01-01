using System.Reflection;
using KeyboardSwitcher.App.Logging;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Replacement;
using KeyboardSwitcher.Windows.Startup;
using Microsoft.Extensions.Logging;

namespace KeyboardSwitcher.App.Tests.Logging;

public sealed class ProgramLogTests : IDisposable
{
  private const string Secret = "Секрет";

  private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

  private readonly LogDirectory _directory = new();
  private readonly ManualClock _clock = new();
  private readonly LogFiles _files;
  private readonly ProgramLog _log;

  public ProgramLogTests()
  {
    _files = new LogFiles(_directory.ProgramFolder, LogSettings.Default, _clock);
    _log = new ProgramLog(_files.CreateLogger(""), _clock);
  }

  public void Dispose()
  {
    _files.Dispose();
    _directory.Dispose();
  }

  [Fact]
  [Trait("Requirement", "LOG-1")]
  public void OnCorrection_AllKinds_WritesDirectionReasonOutcomeAndDuration()
  {
    var report = CreateCorrection();
    _log.OnCorrection(report);
    _log.OnCorrection(report with { Outcome = InputOutcome.LayoutNotChanged });
    _log.OnCorrection(report with { Kind = CorrectionKind.Selection, From = null, Reason = null, Moment = null });

    Assert.Equal(
      [
        "[INF] Correction Automatic: Completed, Russian to English, Algorithm, EndOfWord, mode Normal, 35 ms",
        "[WRN] Correction Automatic: LayoutNotChanged, Russian to English, Algorithm, EndOfWord, mode Normal, 35 ms",
        "[INF] Correction Selection: Completed, unknown to English, mode Normal, 35 ms",
      ],
      ReadEntries());
  }

  [Fact]
  [Trait("Requirement", "SEC-3")]
  public void Events_NormalTyping_MakeNoEntries()
  {
    foreach (var moment in Enum.GetValues<WordMoment>())
    {
      _log.OnDecision(new DecisionReport(moment, SkipReason.NotNeeded, ApplicationMode.Normal, TimeSpan.Zero));
    }

    foreach (var reason in Enum.GetValues<BufferResetReason>())
    {
      _log.OnBufferReset(reason);
    }

    _log.OnFocusMayMove();
    _log.OnLayoutMayChange();
    _log.OnFocusChanged(FocusSnapshot.Unknown, default);
    _log.OnLayoutRead(default);
    _log.OnObstaclesChanged(AutoCorrectionObstacles.ForeignLayout | AutoCorrectionObstacles.PasswordField);
    _log.OnObstaclesChanged(AutoCorrectionObstacles.None);

    Assert.Empty(ReadEntries());
  }

  [Fact]
  [Trait("Requirement", "LOG-1")]
  public void OnStartedAndOnStopped_Info_WriteTheVersions()
  {
    _log.OnStarted();
    _log.OnStopped();

    var entries = ReadEntries();
    Assert.Matches(@"^\[INF\] Started: version \d+\.\d+\.\d+\.\d+, Windows 10\.0\.\d+\.\d+, \.NET \d+\.\d+\.\d+", entries[0]);
    Assert.Equal("[INF] Stopped", entries[1]);
  }

  [Fact]
  [Trait("Requirement", "FR-75")]
  public void OnMenuPrepared_Time_IsWrittenInMilliseconds()
  {
    _log.OnMenuPrepared(TimeSpan.FromMilliseconds(812.6));

    Assert.Equal(["[INF] Menu prepared 812 ms after the start of the process"], ReadEntries());
  }

  [Fact]
  [Trait("Requirement", "FR-75")]
  public void OnMenuOpened_AllSteps_AreWrittenInMilliseconds()
  {
    var opening = new MenuOpening();
    opening.EndMenu();
    opening.EndWindow();
    opening.EndForeground();
    opening.EndPopup();

    _log.OnMenuOpened(opening);

    Assert.Matches(
      @"^\[INF\] Menu opened in \d+ ms: menu \d+ ms, window \d+ ms, foreground \d+ ms, popup \d+ ms; "
        + @"in it compilation \d+ ms, garbage collection \d+ ms$",
      Assert.Single(ReadEntries()));
    Assert.Equal(opening.Total, opening.Menu + opening.Window + opening.Foreground + opening.Popup);
  }

  [Fact]
  [Trait("Requirement", "LOG-1")]
  public void OnObstaclesChanged_MissingData_IsAWarningOnce()
  {
    _log.OnObstaclesChanged(AutoCorrectionObstacles.MissingData);
    _log.OnObstaclesChanged(AutoCorrectionObstacles.MissingData | AutoCorrectionObstacles.ElevatedWindow);
    _log.OnObstaclesChanged(AutoCorrectionObstacles.None);

    Assert.Equal(
      ["[WRN] Automatic correction is not possible: MissingData", "[INF] Automatic correction is possible again"],
      ReadEntries());
  }

  [Fact]
  [Trait("Requirement", "SEC-3")]
  public void OnSettingsLoaded_ProblemInARule_WritesThePlaceAndNoValue()
  {
    _log.OnSettingsLoaded(new SettingsLoadResult(AppSettings.Default, SettingsLoadStatus.NoFile, []));
    _log.OnSettingsLoaded(new SettingsLoadResult(
      AppSettings.Default, SettingsLoadStatus.Loaded, [new("wordRules[2].text", WordRuleError.EmptyText)]));

    Assert.Equal(
      [
        "[INF] Settings: NoFile",
        "[WRN] Settings: Loaded, values not used: 1",
        "[WRN] Setting not used: SettingsProblem { Setting = wordRules[2].text, Reason = EmptyText }",
      ],
      ReadEntries());
  }

  [Fact]
  [Trait("Requirement", "SEC-3")]
  public void OnSettingsChanged_SomeSettings_WritesOnlyTheirNames()
  {
    var before = AppSettings.Default;
    var after = before with { WordRules = [CreateRule()], Log = new LogSettings { DaysToKeep = 3 } };

    _log.OnSettingsChanged(before, after);
    _log.OnSettingsChanged(after, after with { WordRules = [CreateRule()] });
    _log.OnSettingsNotSaved(SettingsSaveError.NoWriteAccess);

    Assert.Equal(["[INF] Settings changed: WordRules, Log", "[ERR] Settings not saved: NoWriteAccess"], ReadEntries());
  }

  [Fact]
  [Trait("Requirement", "FR-83")]
  public void OnAutostartChecked_FolderWasMoved_WritesItWithoutThePath()
  {
    _log.OnAutostartChecked(AutostartCorrection.NotNeeded);
    _log.OnAutostartChecked(AutostartCorrection.Corrected);
    _log.OnAutostartChecked(AutostartCorrection.Failed);

    Assert.Equal(
      [
        "[INF] Autostart has the new folder of the program",
        "[WRN] Autostart not changed to the new folder of the program",
      ],
      ReadEntries());
  }

  [Fact]
  [Trait("Requirement", "LOG-1")]
  public void Compare_EverySetting_HasItsName()
  {
    Assert.True(ProcessName.TryCreate("app", out var process));
    Assert.True(LayoutId.TryCreate("00000419", out var russian));
    Assert.True(LayoutSettings.TryCreate(russian, null, out var layouts));
    Assert.True(Hotkey.TryParse("Shift+F9", out var hotkey, out _));
    Assert.True(HotkeySettings.TryCreate(hotkey, HotkeySettings.Default.ConvertSelection, out var hotkeys, out _));
    var old = AppSettings.Default;
    var changed = new AppSettings
    {
      InterfaceLanguage = InterfaceLanguage.English,
      IsAutoCorrectionOn = false,
      IsLetterCaseCorrectionOn = false,
      Layouts = layouts,
      Hotkeys = hotkeys,
      Applications = old.Applications.With(new ApplicationProfile(process, new ApplicationBehavior { Mode = ApplicationMode.Off })),
      WordRules = [CreateRule()],
      Sounds = new SoundSettings { IsOn = false },
      Log = new LogSettings { IsOn = false },
      Telemetry = new TelemetrySettings { IsOn = true },
      IsStatisticsOn = true,
      Window = new WindowSettings { IsMaximized = true },
    };

    // A new setting without a name would be missed by the comparison, so this test has to fail for it.
    var names = typeof(AppSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(property => property.Name);
    Assert.Equal(names.Order(), Enum.GetNames<ChangedSettings>().Where(name => name != "None").Order());
    Assert.Equal(Enum.GetValues<ChangedSettings>().Aggregate((all, next) => all | next), ProgramLog.Compare(old, changed));
  }

  [Fact]
  [Trait("Requirement", "LOG-1")]
  [Trait("Requirement", "SEC-3")]
  public void OnProblem_SameProblemWithEveryKey_IsLoggedOnceAMinuteWithTheNumber()
  {
    for (var i = 0; i < 50; i++)
    {
      _log.OnProblem(InputProblem.HandlerFailed, typeof(InvalidOperationException));
    }

    _log.OnProblem(InputProblem.HandlerFailed, null);
    _clock.Advance(ProblemLimiter.Interval);
    _log.OnProblem(InputProblem.HandlerFailed, typeof(InvalidOperationException));

    Assert.Equal(
      [
        "[ERR] Input problem HandlerFailed: System.InvalidOperationException, not logged before: 0",
        "[ERR] Input problem HandlerFailed: no exception, not logged before: 0",
        "[ERR] Input problem HandlerFailed: System.InvalidOperationException, not logged before: 49",
      ],
      ReadEntries());
  }

  [Fact]
  [Trait("Requirement", "SEC-3")]
  public void OnUnhandledError_InnerErrors_WritesTypesAndStacksWithoutMessagesAndFolders()
  {
    var error = new AggregateException(
      Secret, Throw(new IOException(Secret, Throw(new FormatException(Secret)))), Throw(new ArgumentException(Secret, Secret)));

    _log.OnUnhandledError(ErrorOrigin.Thread, error);
    Assert.True(_files.Flush(Timeout));

    var content = _directory.ReadAll();
    Assert.Contains("[ERR] Unhandled error, Thread: System.AggregateException (0x", content, StringComparison.Ordinal);
    Assert.Contains("---> System.IO.IOException (0x", content, StringComparison.Ordinal);
    Assert.Contains("---> System.FormatException (0x", content, StringComparison.Ordinal);
    Assert.Contains("---> System.ArgumentException (0x", content, StringComparison.Ordinal);
    Assert.Matches(@"   at KeyboardSwitcher\.App\.Tests\.Logging\.ProgramLogTests\.Throw in ProgramLogTests\.cs:\d+", content);
    Assert.DoesNotContain(Secret, content, StringComparison.Ordinal);
    Assert.DoesNotContain('\\', content);
  }

  [Fact]
  [Trait("Requirement", "LOG-1")]
  [Trait("Requirement", "NFR-6")]
  public void OnThreadError_AfterTheSameErrorOfTheInterface_LogsItOnceAndEndsTheProcessLast()
  {
    var error = new InvalidOperationException(Secret);
    var steps = new List<string>();
    string[] entries = [];
    using var errors = new UnhandledErrors(
      _log,
      _files,
      () =>
      {
        // Nothing but the handler has flushed the log.
        entries = ReadEntries(isFlushed: true);
        steps.Add("release");
      },
      () => steps.Add("end"));

    errors.OnInterfaceError(error);
    errors.OnThreadError(this, new UnhandledExceptionEventArgs(error, isTerminating: true));

    Assert.StartsWith(
      "[ERR] Unhandled error, UserInterface: System.InvalidOperationException", Assert.Single(entries), StringComparison.Ordinal);
    Assert.Equal(["release", "end"], steps);
  }

  [Fact]
  [Trait("Requirement", "SEC-3")]
  [Trait("Requirement", "NFR-6")]
  public void OnThreadError_ReleaseFails_EndsTheProcessBeforeWindowsGetsTheMessage()
  {
    var ends = 0;
    using var errors = new UnhandledErrors(_log, _files, () => throw new TimeoutException(), () => ends++);

    Assert.Throws<TimeoutException>(
      () => errors.OnThreadError(this, new UnhandledExceptionEventArgs(new IOException(Secret), isTerminating: true)));

    Assert.Equal(1, ends);
    Assert.StartsWith(
      "[ERR] Unhandled error, Thread: System.IO.IOException", Assert.Single(ReadEntries()), StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "LOG-1")]
  public void OnTaskError_UnobservedError_IsLoggedWithTheInnerError()
  {
    using var errors = new UnhandledErrors(_log, _files, () => { }, () => { });

    errors.OnTaskError(null, new UnobservedTaskExceptionEventArgs(new AggregateException(new TimeoutException(Secret))));

    var entries = ReadEntries();
    Assert.StartsWith("[ERR] Unhandled error, Task: System.AggregateException", entries[0], StringComparison.Ordinal);
    Assert.StartsWith(" ---> System.TimeoutException", entries[1], StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "SEC-2")]
  [Trait("Requirement", "SEC-3")]
  [Trait("Requirement", "TST-6")]
  public void Events_WithMarkedText_NeverWriteTheText()
  {
    Assert.True(ProcessName.TryCreate(Secret, out var process));
    Assert.True(LayoutId.TryCreate("00000419", out var id));
    var settings = AppSettings.Default with
    {
      WordRules = [CreateRule()],
      Applications = AppSettings.Default.Applications.With(new ApplicationProfile(process, ApplicationBehavior.Standard)),
    };
    var layout = new InstalledLayout(0x04190419, id, Secret);
    var layouts = new LayoutSnapshot([layout.Handle], [layout], LayoutSettings.Default, null);
    var reading = new LayoutReading(ActiveLayout.Foreign(null), layout, 0, false);

    _log.OnStarted();
    _log.OnSettingsLoaded(new SettingsLoadResult(
      settings, SettingsLoadStatus.Damaged, [new("wordRules[0]", WordRuleError.EmptyText)], Secret));
    _log.OnSettingsChanged(AppSettings.Default, settings);
    foreach (var error in Enum.GetValues<SettingsSaveError>())
    {
      _log.OnSettingsNotSaved(error);
    }

    foreach (var kind in Enum.GetValues<CorrectionKind>())
    {
      foreach (var outcome in Enum.GetValues<InputOutcome>())
      {
        _log.OnCorrection(CreateCorrection() with { Kind = kind, Outcome = outcome });
      }
    }

    foreach (var reason in Enum.GetValues<BufferResetReason>())
    {
      _log.OnBufferReset(reason);
    }

    _log.OnDecision(new DecisionReport(WordMoment.EndOfWord, null, ApplicationMode.Normal, TimeSpan.Zero));
    _log.OnObstaclesChanged(AutoCorrectionObstacles.MissingLayout);
    _log.OnHookReinstalled();
    _log.OnFocusMayMove();
    _log.OnLayoutMayChange();
    _log.OnHookInstalled(TimeSpan.FromSeconds(1));
    _log.OnMenuPrepared(TimeSpan.FromSeconds(1));
    _log.OnMenuOpened(new());
    _log.OnPuntoSwitcherFound();
    _log.OnRulesInConflict(1);
    _log.OnDataNotLoaded(Language.Russian, typeof(IOException));
    _log.OnStopIncomplete();
    _log.OnFocusChanged(new FocusSnapshot(default, FieldState.Text, Secret), reading);
    _log.OnLayoutRead(reading);
    _log.OnLayoutsChanged(layouts);
    foreach (var type in new[] { null, typeof(IOException) })
    {
      Array.ForEach(Enum.GetValues<InputProblem>(), problem => _log.OnProblem(problem, type));
      Array.ForEach(Enum.GetValues<FocusProblem>(), problem => _log.OnProblem(problem, type));
      Array.ForEach(Enum.GetValues<ReplacementProblem>(), problem => _log.OnProblem(problem, type));
    }

    foreach (var origin in Enum.GetValues<ErrorOrigin>())
    {
      _log.OnUnhandledError(origin, Throw(new IOException(Secret) { Source = Secret, HelpLink = Secret, Data = { [Secret] = Secret } }));
    }

    _log.OnStopped();
    Assert.True(_files.Flush(Timeout));

    var content = _directory.ReadAll();
    Assert.Contains("Stopped", content, StringComparison.Ordinal);
    Assert.DoesNotContain("lost", content, StringComparison.Ordinal);
    Assert.DoesNotContain(Secret, content, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  [Trait("Requirement", "SEC-2")]
  [Trait("Requirement", "SEC-3")]
  public void LogMessages_AllParameters_CannotHoldText()
  {
    Type[] allowed =
    [
      typeof(ILogger), typeof(int), typeof(long), typeof(Version), typeof(ErrorDetails), typeof(SettingsProblem),
      typeof(Direction),
    ];
    var parameters = typeof(LogMessages)
      .GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
      .SelectMany(method => method.GetParameters())
      .Select(parameter => Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType)
      .ToArray();

    Assert.NotEmpty(parameters);
    Assert.All(parameters, type => Assert.True(type.IsEnum || allowed.Contains(type), type.ToString()));
  }

  private static CorrectionReport CreateCorrection() => new(
    CorrectionKind.Automatic,
    InputOutcome.Completed,
    Language.Russian,
    Language.English,
    CorrectionReason.Algorithm,
    WordMoment.EndOfWord,
    ApplicationMode.Normal,
    TimeSpan.FromMilliseconds(35.4));

  private static WordRule CreateRule()
  {
    Assert.True(WordRule.TryCreate(Secret, WordRuleAction.DoNotCorrect, out var rule, out _));
    return rule;
  }

  private static Exception Throw(Exception exception)
  {
    try
    {
      throw exception;
    }
    catch (Exception caught)
    {
      return caught;
    }
  }

  /// <summary>Returns the lines without their time.</summary>
  private string[] ReadEntries(bool isFlushed = false)
  {
    Assert.True(isFlushed || _files.Flush(Timeout));
    return
    [
      .. _directory.ReadAll()
        .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
        .Select(line => line.StartsWith("2026-", StringComparison.Ordinal) ? line[(line.IndexOf('[', StringComparison.Ordinal))..] : line),
    ];
  }
}
