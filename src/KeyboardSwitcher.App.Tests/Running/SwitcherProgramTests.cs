using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using KeyboardSwitcher.App.Offers;
using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Statistics;
using KeyboardSwitcher.App.Tests.Logging;
using KeyboardSwitcher.App.Tests.Telemetry;
using KeyboardSwitcher.App.Tests.Tray;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Statistics;
using KeyboardSwitcher.Core.Tests.Correction;
using KeyboardSwitcher.Windows.Tests;
using KeyboardSwitcher.Windows.Tests.Input;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.App.Tests.Running;

/// <summary>The whole program with its real threads, files and data, but without the real Windows.</summary>
/// <remarks>The corrections count for the metrics, which are global in the process.</remarks>
[Collection(TelemetryGroup.Name)]
public sealed class SwitcherProgramTests : IDisposable
{
  private static readonly (byte VirtualKey, byte ScanCode) Enter = (0x0D, 0x1C);
  private static readonly (byte VirtualKey, byte ScanCode) Space = (0x20, 0x39);
  private static readonly (byte VirtualKey, byte ScanCode) F9 = (0x78, 0x43);

  private readonly string _instance = $"KeyboardSwitcherTests-{Guid.NewGuid()}";
  private readonly LogDirectory _directory = new();
  private readonly InterfaceRecorder _interface = new();
  private readonly FakeWindows _windows = new();
  private SwitcherProgram _program;

  public SwitcherProgramTests()
  {
    CopyData();
    _program = Create(_windows);
  }

  private string SettingsPath => Path.Combine(_directory.ProgramFolder, "settings.json");

  private string StatisticsPath => Path.Combine(_directory.ProgramFolder, StatisticsStore.FileName);

  public void Dispose()
  {
    _program.Dispose();
    _directory.Dispose();
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  [Trait("Requirement", "FR-76")]
  public void Start_WrongWord_IsCorrectedLoggedAndReported()
  {
    var inputThread = 0;
    var reportThread = 0;
    _interface.OnReport = () => reportThread = Environment.CurrentManagedThreadId;

    Assert.True(_program.Start());
    _windows.WaitForField();
    inputThread = _windows.OnInputThread(_ => Environment.CurrentManagedThreadId);
    _windows.Type("ghbdtn ");
    _windows.WaitUntilIdle();

    Guard.WaitFor(() => reportThread != 0);
    Assert.Equal("привет ", _windows.Program.Screen);
    Assert.True(Assert.Single(_interface.Corrections).IsTextChanged);
    Assert.NotEqual(inputThread, reportThread);
    Assert.Empty(_interface.Problems);

    _directory.End(_program);
    var log = _directory.ReadAll();
    Assert.Contains("Correction Automatic: Completed", log, StringComparison.Ordinal);
    Assert.DoesNotContain("привет", log, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain("ghbdtn", log, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  [Trait("Requirement", "NFR-1")]
  [Trait("Requirement", "SEC-5")]
  public void Start_HookIsInstalled_DataAndLayoutsWereReadyBefore()
  {
    Assert.True(_program.Start());

    // Only the window is not known yet.
    Assert.Equal(AutoCorrectionObstacles.ForeignLayout, _windows.FirstObstacles);
    Assert.True(_program.State is { IsHookInstalled: true, Layouts.Working: not null });

    _directory.End(_program);
    var log = _directory.ReadAll();
    var steps = new[] { "Settings: ", "Keyboard hook installed ", "Started: ", "Stopped" };
    var places = steps.Select(step => log.IndexOf(step, StringComparison.Ordinal)).ToArray();
    Assert.DoesNotContain(-1, places);
    Assert.Equal(places.Order(), places);
  }

  [Theory]
  [InlineData("words.ru.dat", false)]
  [InlineData("trigrams.en.dat", false)]
  [InlineData("words.en.dat", true)]
  [InlineData("trigrams.ru.dat", true)]
  [Trait("Requirement", "FR-30")]
  [Trait("Requirement", "FR-71")]
  public void Start_DataMissingOrDamaged_OnlyTheHotkeyCorrects(string name, bool isDamaged)
  {
    var path = Path.Combine(_directory.ProgramFolder, "data", name);
    if (isDamaged)
    {
      File.WriteAllBytes(path, File.ReadAllBytes(path)[..100]);
    }
    else
    {
      File.Delete(path);
    }

    Assert.True(_program.Start());
    _windows.WaitForField();
    _windows.Type("ghbdtn");
    _windows.WaitUntilIdle();
    Assert.Equal("ghbdtn", _windows.Program.Screen);

    _windows.Press(HookEvents.Pause, HookEvents.PauseScan);
    _windows.WaitUntilIdle();
    Assert.Equal("привет", _windows.Program.Screen);

    Assert.True(_program.State!.Obstacles.HasFlag(AutoCorrectionObstacles.MissingData));
    Guard.WaitFor(() => _interface.Problems.Contains(ProgramProblem.DataNotLoaded));
    _directory.End(_program);
    Assert.Contains("[ERR] Language data not loaded: ", _directory.ReadAll(), StringComparison.Ordinal);
  }

  /// <summary>The engine asks, the focus thread reads the field, and the answer comes back to the engine.</summary>
  [Fact]
  [Trait("Requirement", "FR-60")]
  public void Start_FieldClearedWithBackspace_ShortWordIsCorrected()
  {
    var hasAnswer = false;
    _windows.Cursor = CursorPlace.LineStart;
    _windows.OnCursorFound = () => Volatile.Write(ref hasAnswer, true);
    Assert.True(_program.Start());
    _windows.WaitForField();

    _windows.Press(virtualKey: 0x08, scanCode: 0x0E);
    _windows.WaitUntilIdle();
    Guard.WaitFor(() => Volatile.Read(ref hasAnswer));
    _windows.Type("yj ");
    _windows.WaitUntilIdle();

    Assert.Equal("но ", _windows.Program.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-84")]
  public void ChangeSettings_WhileRunning_ChangesAllPartsAndTheFile()
  {
    Assert.True(_program.Start());
    _windows.WaitForField();

    Assert.Null(_program.ChangeSettings(settings => settings with { IsAutoCorrectionOn = false }));
    _windows.Type("ghbdtn ");
    _windows.WaitUntilIdle();
    Assert.Equal("ghbdtn ", _windows.Program.Screen);
    Assert.True(_program.State!.Obstacles.HasFlag(AutoCorrectionObstacles.TurnedOff));

    Assert.Null(_program.ChangeSettings(settings => settings with { IsAutoCorrectionOn = true }));
    _windows.Type("ghbdtn ");
    _windows.WaitUntilIdle();
    Assert.Equal("ghbdtn привет ", _windows.Program.Screen);

    Assert.Null(_program.ChangeSettings(settings => settings with { Log = new LogSettings { IsOn = false } }));
    Guard.WaitFor(() => _interface.States.LastOrDefault() is { Settings: { IsAutoCorrectionOn: true, Log.IsOn: false } });
    Assert.False(new SettingsStore(_directory.ProgramFolder).Load().Settings.Log.IsOn);
    _directory.End(_program);
    Assert.DoesNotContain("Stopped", _directory.ReadAll(), StringComparison.Ordinal);
  }

  /// <summary>
  /// Acceptance criterion 17 of the PRD: the section "Programs" with the running program, and the same file after a restart.
  /// </summary>
  [Theory]
  [InlineData(ApplicationMode.Normal)]
  [InlineData(ApplicationMode.Careful)]
  [Trait("Requirement", "FR-15")]
  [Trait("Requirement", "FR-33")]
  [Trait("Requirement", "FR-84")]
  public async Task Programs_MarkedAsTerminal_AppliesAtOnceAndAfterARestart(ApplicationMode mode)
  {
    Assert.True(Hotkey.TryParse("F9", out var selection, out _));
    Assert.True(HotkeySettings.TryCreate(HotkeySettings.Default.ConvertWord, selection, out var hotkeys, out _));
    Assert.True(_program.Start());
    _windows.WaitForField();
    _program.ChangeSettings(settings => settings with { Hotkeys = hotkeys });
    var changes = new SettingsChanges(_program.ChangeSettings, error => throw error);
    changes.Show(_program.State!.Settings);
    var section = new ProgramsSection(changes, null, () => [], error => throw error) { NewName = "editor" };
    section.Add.Execute(null);
    section.Mode = section.Modes.Single(choice => choice.Value == mode);
    await changes.LastChange;

    _windows.Clipboard.Selected = "руддщ";
    TypeAndPress(_windows, "", F9);
    Assert.Equal(["hello"], _windows.Clipboard.Pasted);

    section.IsTerminal = true;
    await changes.LastChange;
    AssertIsTerminal(_windows, conversions: 1);

    _program.Dispose();
    var windows = new FakeWindows();
    windows.Clipboard.Selected = "руддщ";
    _program = Create(windows);
    Assert.True(_program.Start());
    windows.WaitForField();
    Assert.Equal(mode, _program.State!.Settings.Applications.GetBehavior("editor").Mode);
    AssertIsTerminal(windows, conversions: 0);

    static void AssertIsTerminal(FakeWindows windows, int conversions)
    {
      TypeAndPress(windows, "", F9);
      Assert.Equal(conversions, windows.Clipboard.Pasted.Count);

      // Short words, because the normal mode corrects longer ones before their end. Enter is the last key, because the
      // program reads the field again after it.
      TypeAndPress(windows, "xnj", Space);
      Assert.Equal("что ", windows.Program.Screen);
      TypeAndPress(windows, "the", Enter);
      Assert.Equal("что еру\n", windows.Program.Screen);
    }

    static void TypeAndPress(FakeWindows windows, string text, (byte VirtualKey, byte ScanCode) key)
    {
      windows.Type(text);
      windows.Press(key.VirtualKey, key.ScanCode);
      windows.WaitUntilIdle();
    }
  }

  /// <summary>The section "Diagnostics" with the running program: the log and the telemetry follow without a restart.</summary>
  [Fact]
  [Trait("Requirement", "FR-84")]
  [Trait("Requirement", "LOG-3")]
  [Trait("Requirement", "TEL-1")]
  [Trait("Requirement", "TEL-4")]
  public async Task Diagnostics_ChangedWhileRunning_ApplyAtOnce()
  {
    await using var receiver = await TestReceiver.StartAsync();
    Assert.True(_program.Start());
    _windows.WaitForField();
    var changes = new SettingsChanges(_program.ChangeSettings, error => throw error);
    changes.Show(_program.State!.Settings);
    var section = new DiagnosticsSection(changes, _directory.LogFolder, _ => { }, error => throw error);

    section.Level = section.Levels.Single(level => level.Value == LogSeverity.Error);
    await changes.LastChange;
    _windows.Type("ghbdtn ");
    _windows.WaitUntilIdle();
    Guard.WaitFor(() => _interface.Corrections.Count == 1);
    Assert.Equal(0, receiver.Connections);

    section.Level = section.Levels.Single(level => level.Value == LogSeverity.Info);
    section.AreProcessNamesAllowed = true;
    section.Address = $"http://127.0.0.1:{receiver.Port}";
    section.FinishAddress();
    section.IsTelemetryOn = true;
    await changes.LastChange;

    // The change of the settings returns before the export has started. The log entry comes with every try.
    Guard.WaitFor(() =>
    {
      _program.ChangeSettings(settings => settings with { IsLetterCaseCorrectionOn = !settings.IsLetterCaseCorrectionOn });
      Thread.Sleep(200);
      return !receiver.Requests.IsEmpty;
    });
    _windows.Layouts.Active = FakeLayoutSystem.English;
    Guard.WaitFor(() => _program.State.ActiveLayout?.Handle == FakeLayoutSystem.English);
    _windows.Type("ghbdtn ");
    _windows.WaitUntilIdle();
    Guard.WaitFor(() => new ReceivedTelemetry(receiver.Requests).Attributes
      .Contains(("keyboardswitcher.process.name", "editor")));

    section.IsTelemetryOn = false;
    await changes.LastChange;
    Guard.WaitFor(() => receiver.OpenConnections == 0);
    _directory.End(_program);
    var log = _directory.ReadAll();
    Assert.Equal(1, Count("Correction Automatic: Completed"));
    Assert.DoesNotContain("editor", log, StringComparison.Ordinal);

    int Count(string text) => log.Split(text).Length - 1;
  }

  /// <summary>Acceptance criterion 20 of the PRD, also with an old file.</summary>
  [Theory]
  [InlineData(null)]
  [InlineData("{ an old file")]
  [Trait("Requirement", "FR-113")]
  public void Statistics_Off_NoFileIsCreatedOrChanged(string? content)
  {
    if (content is not null)
    {
      File.WriteAllText(StatisticsPath, content);
    }

    Assert.True(_program.Start());
    _windows.WaitForField();
    _windows.Type("ghbdtn ");
    _windows.WaitUntilIdle();
    Assert.Equal(default, _program.ReadStatistics().History.Total);
    _directory.End(_program);

    Assert.Equal(content, File.Exists(StatisticsPath) ? File.ReadAllText(StatisticsPath) : null);
    Assert.Equal(content is null ? 0 : 1, Directory.GetFiles(_directory.ProgramFolder, "statistics*").Length);
  }

  /// <summary>Acceptance criteria 21 and 22 of the PRD, without telemetry.</summary>
  [Fact]
  [Trait("Requirement", "FR-110")]
  [Trait("Requirement", "FR-113")]
  [Trait("Requirement", "FR-114")]
  [Trait("Requirement", "FR-115")]
  [Trait("Requirement", "SEC-6")]
  [Trait("Requirement", "CFG-3")]
  public void Statistics_TurnedOnWhileRunning_CountsSurviveARestartUntilTheyAreDeleted()
  {
    Assert.True(_program.Start());
    _windows.WaitForField();
    Assert.Null(_program.ChangeSettings(settings => settings with { IsStatisticsOn = true }));

    // Corrected, undone, brought back.
    _windows.Type("ghbdtn ");
    _windows.WaitUntilIdle();
    for (var press = 0; press < 2; press++)
    {
      _windows.Press(HookEvents.Pause, HookEvents.PauseScan);
      _windows.WaitUntilIdle();
    }

    CorrectionCounts expected = new() { ToRussian = 1, Undone = 1 };
    Assert.Equal(expected, _program.ReadStatistics().History.Total);
    Assert.False(File.Exists(StatisticsPath));
    _directory.End(_program);

    var content = File.ReadAllText(StatisticsPath);
    Assert.All(
      ["ghbdtn", "привет", "editor"], text => Assert.DoesNotContain(text, content, StringComparison.OrdinalIgnoreCase));
    _program = Create(new FakeWindows());
    Assert.True(_program.Start());
    Assert.Equal(expected, _program.ReadStatistics().History.Total);

    Assert.True(_program.DeleteStatistics());
    Assert.Equal(default, _program.ReadStatistics().History.Total);
    _directory.End(_program);
    Assert.Empty(Directory.GetFiles(_directory.ProgramFolder, "statistics*"));
  }

  [Fact]
  [Trait("Requirement", "FR-36")]
  [Trait("Requirement", "FR-84")]
  public void ChangeSettings_OtherHotkey_ReplacesTheOldOneAtOnce()
  {
    Assert.True(_program.Start());
    _windows.WaitForField();
    Assert.True(Hotkey.TryParse("F9", out var word, out _));
    Assert.True(HotkeySettings.TryCreate(word, HotkeySettings.Default.ConvertSelection, out var hotkeys, out _));

    _program.ChangeSettings(settings => settings with { IsAutoCorrectionOn = false, Hotkeys = hotkeys });
    _windows.Type("ghbdtn");
    _windows.Press((byte)HotkeyKey.F9, 0x43);
    _windows.WaitUntilIdle();
    Assert.Equal("привет", _windows.Program.Screen);

    Assert.Equal("F9", new SettingsStore(_directory.ProgramFolder).Load().Settings.Hotkeys.ConvertWord.ToText());
    _windows.Press(HookEvents.Pause, HookEvents.PauseScan);
    _windows.WaitUntilIdle();
    Assert.Equal("привет", _windows.Program.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-58")]
  public void ChangeSettings_RulesInConflict_AreReported()
  {
    Assert.True(_program.Start());
    Assert.True(WordRule.TryCreate("привет", WordRuleAction.DoNotCorrect, out var keep, out _));
    Assert.True(WordRule.TryCreate("ghbdtn", WordRuleAction.AlwaysThisVariant, out var correct, out _));

    _program.ChangeSettings(settings => settings with { WordRules = [keep, correct] });
    Guard.WaitFor(() => _interface.Problems.Contains(ProgramProblem.RulesInConflict));

    _program.ChangeSettings(settings => settings with { WordRules = [keep] });
    Guard.WaitFor(() => _interface.Solved.Contains(ProgramProblem.RulesInConflict));
  }

  /// <summary>The whole way of a word that the user undoes twice: it leaves the memory only after the consent.</summary>
  [Fact]
  [Trait("Requirement", "FR-54")]
  [Trait("Requirement", "SEC-2")]
  [Trait("Requirement", "SEC-3")]
  public async Task OnRuleOffered_WordIsUndoneTwice_IsWrittenOnlyAfterTheConsent()
  {
    var search = new TypedTextSearch("ghbdtn", "привет");
    await using var receiver = await TestReceiver.StartAsync();
    var measurements = new ConcurrentQueue<string>();
    using var listener = ListenToMetrics(measurements);

    // On from the start: a change of the running program takes effect a little later and could miss the corrections.
    Assert.Null(new SettingsStore(_directory.ProgramFolder).Save(
      AppSettings.Default with { Telemetry = receiver.CreateSettings() }));
    Assert.True(_program.Start());
    _windows.WaitForField();
    var changes = new SettingsChanges(_program.ChangeSettings, error => throw error);
    changes.Show(_program.State!.Settings);
    var clock = new TimerClock();
    using var offers = new RuleOfferModel(changes, _ => { }, new(() => true), action => action(), clock);

    for (var round = 0; round < 2; round++)
    {
      Assert.Empty(_interface.Offers);
      _windows.Layouts.Active = FakeLayoutSystem.English;
      Guard.WaitFor(() => _program.State.ActiveLayout?.Handle == FakeLayoutSystem.English);
      _windows.Type("ghbdtn ");
      _windows.WaitUntilIdle();
      _windows.Press(HookEvents.Pause, HookEvents.PauseScan);
      _windows.WaitUntilIdle();
    }

    Guard.WaitFor(() => !_interface.Offers.IsEmpty);
    var word = Assert.Single(_interface.Offers).Word;
    Assert.Equal("ghbdtn", word);
    offers.Offer(word);
    clock.RunNext();
    clock.RunNext();
    Assert.False(offers.IsOpen);

    // Something else is saved meanwhile.
    _program.ChangeSettings(settings => settings with { IsAutoCorrectionOn = false });
    Assert.Empty(search.Find(await File.ReadAllBytesAsync(SettingsPath, TestContext.Current.CancellationToken)));

    offers.Offer(word);
    offers.Accept.Execute(null);
    await offers.LastAccept.WaitAsync(Guard.Time, TestContext.Current.CancellationToken);
    Assert.NotEmpty(search.Find(await File.ReadAllBytesAsync(SettingsPath, TestContext.Current.CancellationToken)));

    // The running program sends these every 5 seconds. The last export at the end has a limit that a slow computer
    // exceeds. The consent is the last entry, so everything about the undone words and the offer comes before it.
    Guard.WaitFor(() => new ReceivedTelemetry(receiver.Requests) is var sent
      && sent.Spans.Count(name => name == "correction.auto") == 2
      && sent.Spans.Count(name => name == "correction.manual") == 2
      && sent.Entries.Count(entry => entry.StartsWith("Correction Undo: ", StringComparison.Ordinal)) == 2
      && sent.Entries.Contains("Settings changed: WordRules"));
    _directory.End(_program);
    Assert.Empty(search.Find(_directory.ReadAll()));
    Assert.All(receiver.Requests, request => Assert.Empty(search.Find(request.Body)));

    // The metrics leave only once a minute, so they are checked where they come from.
    Assert.Equal(2, measurements.Count(text => text.StartsWith("keyboardswitcher.corrections.undone=", StringComparison.Ordinal)));
    Assert.All(measurements, text => Assert.Empty(search.Find(text)));
  }

  /// <summary>The user did not ask for this change, so it says nothing, and the keyboard goes on.</summary>
  [Fact]
  [Trait("Requirement", "FR-85")]
  public void ChangeSettings_SizeOfTheWindow_IsSavedWithoutALogEntryOrAMessage()
  {
    Assert.True(_program.Start());
    Assert.Null(_program.ChangeSettings(settings => settings with { Window = new() { Width = 1200, Height = 700 } }));
    Assert.Equal(1200, new SettingsStore(_directory.ProgramFolder).Load().Settings.Window.Width);

    _directory.DenyWriting(true);
    try
    {
      Assert.NotNull(_program.ChangeSettings(settings => settings with { Window = new() { IsMaximized = true } }));
    }
    finally
    {
      _directory.DenyWriting(false);
    }

    Assert.True(_program.State!.Settings.Window.IsMaximized);
    _directory.End(_program);
    Assert.Empty(_interface.Problems);
    // The first start chooses the layouts, which is another change.
    Assert.DoesNotContain("Settings changed: Window", _directory.ReadAll(), StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "CFG-1")]
  public void ChangeSettings_FolderIsReadOnly_AppliesAndReportsOnceUntilItIsSolved()
  {
    Assert.True(_program.Start());
    _directory.DenyWriting(true);
    try
    {
      Assert.NotNull(_program.ChangeSettings(settings => settings with { IsAutoCorrectionOn = false }));

      Assert.False(_program.State!.Settings.IsAutoCorrectionOn);
      Assert.NotNull(_program.ChangeSettings(settings => settings with { IsAutoCorrectionOn = true }));
    }
    finally
    {
      _directory.DenyWriting(false);
    }

    Assert.Null(_program.ChangeSettings(settings => settings with { IsAutoCorrectionOn = false }));
    Guard.WaitFor(() => _interface.Solved.SequenceEqual([ProgramProblem.SettingsNotSaved]));
    Assert.Equal([ProgramProblem.SettingsNotSaved], _interface.Problems);
  }

  [Fact]
  [Trait("Requirement", "FR-2")]
  public void Start_LayoutAddedAfterTheAutomaticChoice_KeepsTheChoice()
  {
    Assert.True(_program.Start());
    _program.Dispose();

    var windows = new FakeWindows
    {
      Layouts = FakeLayoutSystem.With(FakeLayoutSystem.Dvorak, FakeLayoutSystem.English, FakeLayoutSystem.Russian),
    };
    _program = Create(windows);
    Assert.True(_program.Start());

    Assert.Equal("00000409", _program.State!.Settings.Layouts.English?.Value);
    Assert.NotNull(_program.State.Layouts.Working);
    Assert.Empty(_interface.Problems);
  }

  [Fact]
  [Trait("Requirement", "FR-2")]
  [Trait("Requirement", "FR-6")]
  public void Run_LayoutsComeAndGo_AreReportedChosenAndReportedAgain()
  {
    var installed = _windows.Layouts.Installed;
    installed.Remove(FakeLayoutSystem.Russian);
    Assert.True(_program.Start());
    Guard.WaitFor(() => _interface.Problems.SequenceEqual([ProgramProblem.LayoutNotChosen]));
    Assert.True(_program.State!.Obstacles.HasFlag(AutoCorrectionObstacles.MissingLayout));

    installed.Add(FakeLayoutSystem.Russian);
    Guard.WaitFor(() => _program.State.Settings.Layouts.Russian?.Value == "00000419");
    Guard.WaitFor(() => _interface.Solved.SequenceEqual([ProgramProblem.LayoutNotChosen]));
    Guard.WaitFor(() => !_program.State.Obstacles.HasFlag(AutoCorrectionObstacles.MissingLayout));

    installed.Remove(FakeLayoutSystem.Russian);
    Guard.WaitFor(
      () => _interface.Problems.SequenceEqual([ProgramProblem.LayoutNotChosen, ProgramProblem.LayoutRemoved]));
    Guard.WaitFor(() => _program.State.Obstacles.HasFlag(AutoCorrectionObstacles.MissingLayout));
  }

  [Fact]
  [Trait("Requirement", "CFG-2")]
  public void Start_SettingsOfANewerVersion_AreNotReplacedByTheAutomaticChoice()
  {
    const string Content = """{ "schemaVersion": 1000 }""";
    File.WriteAllText(SettingsPath, Content);

    Assert.True(_program.Start());
    _program.Dispose();

    Assert.Equal(Content, File.ReadAllText(SettingsPath));
  }

  [Fact]
  [Trait("Requirement", "CFG-2")]
  public void Start_SettingsDamaged_StartsWithTheDefaultsAndReports()
  {
    File.WriteAllText(SettingsPath, "{");

    Assert.True(_program.Start());

    Assert.True(_program.State!.Settings.IsAutoCorrectionOn);
    Guard.WaitFor(() => _interface.Problems.SequenceEqual([ProgramProblem.SettingsNotLoaded]));
  }

  [Fact]
  [Trait("Requirement", "FR-100")]
  public void Start_SecondInstance_ChangesNothingUntilTheFirstEnds()
  {
    Assert.True(_program.Start());
    var windows = new FakeWindows();
    using (var second = Create(windows))
    {
      Assert.False(second.Start());
      Assert.Null(second.State);
      Assert.Null(windows.FirstObstacles);
    }

    Guard.WaitFor(() => _interface.SettingsRequests.SequenceEqual([true]));
    Assert.Equal(1, windows.ForegroundPasses);
    _program.Dispose();
    using var third = Create(windows);
    Assert.True(third.Start());
    Assert.Equal(1, windows.ForegroundPasses);
  }

  [Fact]
  [Trait("Requirement", "FR-100")]
  public void Start_SecondInstanceDuringTheStart_OpensTheSettingsWhenTheyAreKnown()
  {
    bool? hasSecondStarted = null;
    _windows.OnCreateLayouts = () =>
    {
      using var second = Create(new FakeWindows());
      hasSecondStarted = second.Start();
      Assert.Null(_program.State);
    };

    Assert.True(_program.Start());

    Assert.False(hasSecondStarted);
    Guard.WaitFor(() => _interface.SettingsRequests.SequenceEqual([true]));
  }

  [Fact]
  [Trait("Requirement", "FR-100")]
  public void Start_SecondInstanceDuringTheEnd_OpensNothingAndDoesNotStart()
  {
    bool? hasSecondStarted = null;
    Assert.True(_program.Start());
    _windows.Input.OnRemoveHook = () =>
    {
      using var second = Create(new FakeWindows());
      hasSecondStarted = second.Start();
    };

    _directory.End(_program);

    Assert.False(hasSecondStarted);
    Assert.Empty(_interface.SettingsRequests);
    Assert.DoesNotContain("[ERR]", _directory.ReadAll(), StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "FR-101")]
  public void Start_PuntoSwitcherRuns_IsReportedOnce()
  {
    _windows.OtherProcess = "punto";

    Assert.True(_program.Start());

    Guard.WaitFor(() => _interface.Problems.SequenceEqual([ProgramProblem.PuntoSwitcherRunning]));
    _directory.End(_program);
    Assert.Contains("[WRN] Punto Switcher is running", _directory.ReadAll(), StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "FR-101")]
  public void Look_PuntoSwitcherStartsLaterAndEnds_TellsEachChangeOnce()
  {
    var changes = new ConcurrentQueue<bool>();
    using var watch = new PuntoSwitcherWatch(_windows, changes.Enqueue, new TimerClock());
    watch.Look();
    Assert.Empty(changes);

    _windows.OtherProcess = "punto";
    watch.Look();
    watch.Look();
    Assert.Equal([true], changes);

    _windows.OtherProcess = null;
    watch.Look();
    watch.Look();
    Assert.Equal([true, false], changes);
  }

  /// <summary>Only the first start opens the settings by itself. Later the message has a button for it.</summary>
  [Theory]
  [InlineData(false, false, true)]
  [InlineData(true, false, false)]
  [InlineData(false, true, false)]
  [Trait("Requirement", "FR-2")]
  public void MustChooseLayouts_SettingsFileAndLayouts_IsTrueOnlyAtTheFirstStart(
    bool hasFile, bool hasBothLayouts, bool expected)
  {
    if (hasFile)
    {
      Assert.Null(new SettingsStore(_directory.ProgramFolder).Save(AppSettings.Default));
    }

    if (!hasBothLayouts)
    {
      _windows.Layouts.Installed.Remove(FakeLayoutSystem.Russian);
    }

    Assert.True(_program.Start());

    Assert.Equal(expected, _program.MustChooseLayouts);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Start_NoHook_KeepsRunningAndReports()
  {
    _windows.Input.CanInstallHook = false;

    Assert.True(_program.Start());

    Assert.False(_program.State!.IsHookInstalled);
    Guard.WaitFor(() => _interface.Problems.SequenceEqual([ProgramProblem.HookNotInstalled]));
    Assert.Null(_program.ChangeSettings(settings => settings with { IsLetterCaseCorrectionOn = false }));
    Guard.WaitFor(() => _program.State.ActiveLayout?.Handle == FakeLayoutSystem.English);
  }

  [Fact]
  [Trait("Requirement", "FR-70")]
  [Trait("Requirement", "FR-71")]
  public void Run_FocusAndLayoutChange_TheStateFollows()
  {
    Assert.True(_program.Start());
    Guard.WaitFor(() => _program.State!.ActiveLayout?.Handle == FakeLayoutSystem.English);

    _windows.Layouts.Active = FakeLayoutSystem.Russian;
    Guard.WaitFor(() => _interface.States.LastOrDefault()?.ActiveLayout?.Handle == FakeLayoutSystem.Russian);

    _windows.Focus.Focus(2, new() { FocusedClass = "Edit", HasPasswordStyle = true });
    Guard.WaitFor(() => _interface.States.LastOrDefault()?.Obstacles.HasFlag(AutoCorrectionObstacles.PasswordField) == true);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void OnCorrection_InterfaceFails_IsLoggedAndTheNextEventComes()
  {
    _interface.OnReport = () => throw new InvalidTimeZoneException("Секрет");
    Assert.True(_program.Start());
    _windows.WaitForField();

    _windows.Type("ghbdtn ");
    _windows.WaitUntilIdle();
    _program.ChangeSettings(settings => settings with { IsAutoCorrectionOn = false });

    Guard.WaitFor(() => _interface.States.LastOrDefault() is { Settings.IsAutoCorrectionOn: false });
    _directory.End(_program);
    var log = _directory.ReadAll();
    Assert.Contains(
      "Unhandled error, UserInterface: System.InvalidTimeZoneException", log, StringComparison.Ordinal);
    Assert.DoesNotContain("Секрет", log, StringComparison.Ordinal);
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  [Trait("Requirement", "NFR-6")]
  [Trait("Requirement", "FR-65")]
  public async Task Dispose_KeysAreHeld_SendsThemAndEndsAllParts(bool isCrash)
  {
    using var mayReplace = new ManualResetEventSlim();
    using var isReplacing = new ManualResetEventSlim();
    _windows.OnReplace = () =>
    {
      isReplacing.Set();
      mayReplace.Wait(Guard.Time);
    };
    Assert.True(_program.Start());
    _windows.WaitForField();
    _windows.Type("ghbdtn ");
    Assert.True(isReplacing.Wait(Guard.Time, TestContext.Current.CancellationToken));
    _windows.Type("f");

    var end = Task.Run(
      () => _directory.End(() =>
      {
        if (isCrash)
        {
          _program.Errors!.OnThreadError(this, new(new IOException("Секрет"), isTerminating: true));
        }
        else
        {
          _program.Dispose();
        }
      }),
      TestContext.Current.CancellationToken);
    Guard.WaitFor(() => _windows.Input.Hook is null);
    mayReplace.Set();
    await end.WaitAsync(Guard.Time, TestContext.Current.CancellationToken);

    // On a very slow computer the threads end after the limit.
    Guard.WaitFor(() => _windows.Clipboard.IsDisposed && _windows.Focus.Stops == 1);
    Assert.Empty(_windows.Program.Down);

    // The correction had not begun, so it is given up, but the space and the letter are there.
    Assert.Equal("ghbdtn f", _windows.Program.Screen);
    Assert.Equal(isCrash ? 1 : 0, _windows.Ends);
    var log = _directory.ReadAll();
    Assert.EndsWith("Stopped", log.TrimEnd(), StringComparison.Ordinal);
    Assert.Equal(isCrash, log.Contains("Unhandled error, Thread: System.IO.IOException", StringComparison.Ordinal));
    Assert.DoesNotContain("Секрет", log, StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Dispose_ThreadHangs_EndsAfterTheLimitWithACompleteLog()
  {
    using var release = new ManualResetEventSlim();
    Assert.True(_program.Start());
    _windows.Block(release);

    // Without the limit it would wait for the thread.
    _directory.End(_program);
    Assert.True(_windows.IsBlocked);
    var log = _directory.ReadAll();
    Assert.Contains("[WRN] Not every thread ended in time", log, StringComparison.Ordinal);
    Assert.EndsWith("Stopped", log.TrimEnd(), StringComparison.Ordinal);

    release.Set();
    Guard.WaitFor(() => _windows.Focus.Stops == 1);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Dispose_BeforeTheStart_StartsNothing()
  {
    _program.Dispose();

    Assert.False(_program.Start());
    Assert.Null(_windows.FirstObstacles);
    _program.Dispose();
  }

  [Fact]
  [Trait("Requirement", "NFR-1")]
  public void WarmUp_WorkingLayouts_MakesCorrections()
  {
    Assert.True(_program.Start());
    var state = _program.State!;

    var warmUp = EngineWarmUp.Run(
      new(state.Settings, state.Layouts.Working, LoadCorrector()), new FakeTime());

    // The first and the third word, and the one of the hotkey.
    Assert.Equal(3, warmUp?.Corrections);
    Assert.Null(EngineWarmUp.Run(new(state.Settings, null, null), TimeProvider.System));
  }

  [Fact]
  [Trait("Requirement", "AL-8")]
  public void ProgramFolder_AfterTheBuild_HasTheDataAndTheLicences()
  {
    string[] names =
    [
      "LICENSE", "data/README.md", "data/licenses/hunspell-en_US.txt", "data/licenses/hunspell-ru.txt",
      "data/words.ru.dat", "data/words.en.dat", "data/trigrams.ru.dat", "data/trigrams.en.dat",
    ];

    Assert.All(names, name => Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, name)), name));
  }

  private WordCorrector? LoadCorrector() => LanguageData.TryLoad(
    _directory.ProgramFolder, new(Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, TimeProvider.System));

  /// <summary>Writes down every measurement of the program with its tags.</summary>
  private static MeterListener ListenToMetrics(ConcurrentQueue<string> measurements)
  {
    var listener = new MeterListener
    {
      InstrumentPublished = (instrument, self) =>
      {
        if (instrument.Meter.Name.StartsWith("KeyboardSwitcher", StringComparison.Ordinal))
        {
          self.EnableMeasurementEvents(instrument);
        }
      },
    };
    listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Add(instrument, value, tags));
    listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Add(instrument, value, tags));
    listener.Start();
    return listener;

    void Add(Instrument instrument, object value, ReadOnlySpan<KeyValuePair<string, object?>> tags) =>
      measurements.Enqueue($"{instrument.Name}={value} {string.Join(", ", tags.ToArray())}");
  }

  private SwitcherProgram Create(FakeWindows windows) =>
    new(_directory.ProgramFolder, _interface, windows, windows.Clock, _instance);

  private void CopyData()
  {
    var target = Directory.CreateDirectory(Path.Combine(_directory.ProgramFolder, "data"));
    foreach (var path in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "data"), "*.dat"))
    {
      File.Copy(path, Path.Combine(target.FullName, Path.GetFileName(path)));
    }
  }
}
