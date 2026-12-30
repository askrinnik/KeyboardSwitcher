using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Tests.Correction;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.Windows.Tests.Focus;

public class FocusTrackerTests
{
  private const nint Browser = 1;
  private const nint Other = 2;
  private const nint Snipping = 3;
  private const nint Grid = 4;
  private const nint Editor = 5;
  private const nint Workbook = 1004;

  private readonly FakeTime _time = new();
  private readonly FakeFocusSystem _system = new();
  private readonly FakeLayoutSystem _layouts = FakeLayoutSystem.With(FakeLayoutSystem.English, FakeLayoutSystem.Russian);
  private readonly FocusRecorder _recorder = new();
  private readonly Questions _questions;
  private readonly Questions _cursorQuestions;
  private readonly FocusTracker _tracker;

  public FocusTrackerTests()
  {
    _layouts.Active = FakeLayoutSystem.English;
    _questions = new(_recorder);
    _cursorQuestions = new(_recorder);
    var settings = LayoutSettings.Default;
    _tracker = new(
      _system,
      _questions,
      _cursorQuestions,
      new LayoutReader(settings, _time, _layouts),
      settings,
      _recorder,
      _time);
  }

  private FocusSnapshot Last => _recorder.Changes.Last();

  /// <summary>A held Backspace repeats faster than this, so only its last character leads to a question.</summary>
  [Fact]
  [Trait("Requirement", "FR-60")]
  public void AskAboutCursor_SeveralTimes_PassesOnlyTheLastQuestionOnAfterAPause()
  {
    FocusText(element: 7);
    for (var question = 1; question <= 3; question++)
    {
      _tracker.AskAboutCursor(question);
      Pass(TimeSpan.FromMilliseconds(30));
    }

    Assert.Equal(0, _cursorQuestions.Count);
    Assert.InRange(_tracker.TimeToNextCheck, TimeSpan.Zero, FocusTracker.DeletionTime);
    Pass(FocusTracker.DeletionTime);
    Assert.Equal((1, 3, Browser), (_cursorQuestions.Count, _cursorQuestions.Last, _cursorQuestions.Window));

    AnswerCursor(2);
    Assert.Empty(_recorder.Cursors);
    AnswerCursor(3);
    Assert.Equal((3, CursorPlace.LineStart), Assert.Single(_recorder.Cursors));
  }

  [Theory]
  [InlineData(8, false, CursorPlace.LineStart)]
  [InlineData(7, true, CursorPlace.LineStart)]
  [InlineData(7, false, CursorPlace.Unknown)]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "SEC-4")]
  public void ReceiveCursor_OtherFieldPasswordOrNoAnswer_ReportsNothing(long element, bool isPassword, CursorPlace place)
  {
    FocusText(element: 7);
    _tracker.AskAboutCursor(1);
    Pass(FocusTracker.DeletionTime);

    AnswerCursor(1, element, isPassword, place);

    Assert.Empty(_recorder.Cursors);
  }

  [Fact]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "FR-64")]
  public void AskAboutCursor_FocusMoves_AsksAndReportsNothing()
  {
    FocusText(element: 7);
    _tracker.AskAboutCursor(1);
    Pass(FocusTracker.DeletionTime);
    _system.Focus(Other);
    AnswerCursor(1);
    Assert.Empty(_recorder.Cursors);

    _tracker.AskAboutCursor(2);
    Pass(FocusTracker.DeletionTime);
    Assert.Equal(1, _cursorQuestions.Count);
  }

  [Theory]
  [InlineData(false, FieldState.Text)]
  [InlineData(true, FieldState.Password)]
  [Trait("Requirement", "SEC-4")]
  [Trait("Requirement", "FR-64")]
  public void Look_AnotherWindow_IsUnknownUntilTheAnswer(bool isPassword, FieldState expected)
  {
    _system.Focus(Browser);
    _tracker.HandleEvent(Browser, isWindowItself: true);

    // The question was asked after the report.
    Assert.Equal(1, _questions.ReportsAtLastQuestion);
    Assert.Equal(new(new(Browser), FieldState.Unknown, "editor", ActiveLayout.Working(Language.English)), Last);

    Answer(element: 7, isPassword);

    Assert.Equal(new(new(Browser, 7), expected, "editor", ActiveLayout.Working(Language.English)), Last);
    Assert.Same(Last, _tracker.Current);
    Assert.Equal(2, _recorder.Changes.Count);
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void Look_PasswordStyle_IsKnownWithoutAQuestion()
  {
    _system.Focus(Browser, new() { FocusedClass = "Edit", HasPasswordStyle = true });

    _tracker.HandleEvent(Browser, isWindowItself: true);

    Assert.Equal([FieldState.Password], _recorder.TakeStates());
    Assert.Equal(0, _questions.Count);
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void RunDue_PasswordStyleChanges_IsNoticedWithoutAnEvent()
  {
    FocusText(element: 0);
    _system.Focus(Browser, new() { FocusedClass = "Edit", HasPasswordStyle = true });
    Pass(FocusTracker.SlowInterval);
    Assert.Equal([FieldState.Password], _recorder.TakeStates());

    _system.Focus(Browser, new() { FocusedClass = "Edit" });
    Pass(FocusTracker.SlowInterval);
    Answer(element: 0);
    Assert.Equal([FieldState.Unknown, FieldState.Text], _recorder.TakeStates());
  }

  [Fact]
  [Trait("Requirement", "FR-71")]
  public void Look_ElevatedWindow_IsKnownWithoutAQuestion()
  {
    _system.Focus(Browser, new() { ProcessName = null, IsElevated = true, HasPasswordStyle = true });

    _tracker.HandleEvent(Browser, isWindowItself: true);

    Assert.Equal(FieldState.Elevated, Assert.Single(_recorder.Changes).State);
    Assert.Equal(0, _questions.Count);
  }

  [Theory]
  [InlineData(false, FieldState.Text)]
  [InlineData(true, FieldState.Elevated)]
  [Trait("Requirement", "FR-40")]
  [Trait("Requirement", "FR-15")]
  public void Look_ConsoleWindow_HasTheNameOfTheConsole(bool isElevated, FieldState expected)
  {
    _system.Focus(
      Browser, new() { ProcessName = "pwsh", TopClass = "ConsoleWindowClass", IsElevated = isElevated });

    _tracker.HandleEvent(Browser, isWindowItself: true);

    Assert.Equal((BuiltInProfiles.ConsoleHost, expected), (Last.ProcessName, Last.State));
    Assert.Equal(0, _questions.Count);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Look_OwnWindow_IsNeverAsked()
  {
    _system.Focus(Browser, new() { IsOwn = true });

    _tracker.HandleEvent(Browser, isWindowItself: true);
    Pass(TimeSpan.FromSeconds(3));

    Assert.Equal([FieldState.Unknown], _recorder.TakeStates());
    Assert.Equal(0, _questions.Count);
  }

  [Fact]
  [Trait("Requirement", "FR-64")]
  public void HandleEvent_SameField_ReportsNothing()
  {
    FocusText(element: 0);

    _tracker.HandleEvent(Browser, isWindowItself: true);
    _tracker.HandleEvent(Other, isWindowItself: false);

    Assert.Empty(_recorder.Changes);
  }

  [Theory]
  [InlineData(7, false, FieldState.Text)]
  [InlineData(8, true, FieldState.Password)]
  [Trait("Requirement", "FR-64")]
  [Trait("Requirement", "SEC-4")]
  public void HandleEvent_PartOfTheSameWindow_IsUnknownWithTheOldFieldUntilTheAnswer(
    long element, bool isPassword, FieldState expected)
  {
    FocusText(element: 7);

    _tracker.HandleEvent(Browser, isWindowItself: false);
    Assert.Equal((new(Browser, 7), FieldState.Unknown), (Last.Field, Last.State));

    Answer(element, isPassword);
    Assert.Equal((new(Browser, element), expected), (Last.Field, Last.State));
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void Receive_ObsoleteAnswer_IsIgnored()
  {
    _system.Focus(Browser);
    _tracker.HandleEvent(Browser, isWindowItself: true);
    var old = _questions.Last;
    _system.Focus(Other);
    _tracker.HandleEvent(Other, isWindowItself: true);
    _recorder.Changes.Clear();

    _tracker.Receive(old, new(FieldAnswerKind.Field, 7));

    Assert.Empty(_recorder.Changes);
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void Receive_WindowChangedWithoutAnEvent_AsksForTheNewOne()
  {
    _system.Focus(Browser);
    _tracker.HandleEvent(Browser, isWindowItself: true);
    _system.Focus(Other);

    Answer(element: 7);

    Assert.Equal((new(Other), FieldState.Unknown), (Last.Field, Last.State));
    Assert.Equal(Other, _questions.Window);
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  [Trait("Requirement", "NFR-7")]
  public void Receive_ProgramCannotAnswer_IsTextAfterTheTimeAndStillAsked()
  {
    _system.Focus(Browser);
    _tracker.HandleEvent(Browser, isWindowItself: true);
    Answer(FieldAnswerKind.Nothing);
    Pass(FocusTracker.CheckInterval);
    Answer(FieldAnswerKind.Nothing);
    Assert.Equal([FieldState.Unknown], _recorder.TakeStates());

    Pass(FocusTracker.AnswerPatience);
    Answer(FieldAnswerKind.Nothing);
    Assert.Equal([FieldState.Text], _recorder.TakeStates());

    Pass(FocusTracker.SlowInterval);
    Answer(element: 7, isPassword: true);
    Assert.Equal([FieldState.Password], _recorder.TakeStates());
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void Receive_ProgramHangs_StaysUnknownUntilItAnswers()
  {
    _system.Focus(Browser);
    _tracker.HandleEvent(Browser, isWindowItself: true);
    for (var i = 0; i < 50; i++)
    {
      Answer(FieldAnswerKind.Hanging);
      Pass(FocusTracker.CheckInterval);
    }

    Assert.Equal([FieldState.Unknown], _recorder.TakeStates());

    Answer(element: 7);
    Assert.Equal([FieldState.Text], _recorder.TakeStates());
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void RunDue_NoAnswer_DoesNotAskAgainAndAgain()
  {
    _system.Focus(Browser);
    _tracker.HandleEvent(Browser, isWindowItself: true);

    for (var i = 0; i < 20; i++)
    {
      Pass(FocusTracker.CheckInterval);
    }

    Assert.Equal(1, _questions.Count);
    Pass(TimeSpan.FromSeconds(1));
    Assert.Equal(2, _questions.Count);
    Assert.Equal([FieldState.Unknown], _recorder.TakeStates());
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  [Trait("Requirement", "FR-64")]
  public void Receive_KnownFieldIsNotAnsweredLater_KeepsTheState(bool isHanging)
  {
    FocusText(element: 7);

    for (var i = 0; i < 20; i++)
    {
      Pass(FocusTracker.SlowInterval);
      Answer(isHanging ? FieldAnswerKind.Hanging : FieldAnswerKind.Nothing);
    }

    Assert.Empty(_recorder.Changes);
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void RunDue_FieldBecomesAPasswordField_IsNoticedWithoutAnEvent()
  {
    FocusText(element: 7);
    Pass(FocusTracker.SlowInterval);
    Assert.Empty(_recorder.Changes);

    Answer(element: 7, isPassword: true);

    Assert.Equal([FieldState.Password], _recorder.TakeStates());
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void Receive_ChromiumAnswersOnlyWithTheWindow_WaitsForTheField()
  {
    _system.Focus(Browser, new() { FocusedClass = "Chrome_WidgetWin_1" });
    _tracker.HandleEvent(Browser, isWindowItself: true);
    Answer(element: 0);
    Assert.Equal([FieldState.Unknown], _recorder.TakeStates());

    Pass(FocusTracker.CheckInterval);
    Answer(element: 7, isPassword: true);
    Assert.Equal([FieldState.Password], _recorder.TakeStates());
  }

  [Fact]
  [Trait("Requirement", "NFR-7")]
  public void Receive_ChromiumNeverNamesAField_IsTextAfterTheTime()
  {
    _system.Focus(Browser, new() { FocusedClass = "Chrome_WidgetWin_1" });
    _tracker.HandleEvent(Browser, isWindowItself: true);
    Answer(element: 0);
    Pass(FocusTracker.AnswerPatience);
    Answer(element: 0);

    Assert.Equal([FieldState.Unknown, FieldState.Text], _recorder.TakeStates());
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void ExpectChange_DrawnField_IsUnknownUntilTheProgramCouldMove()
  {
    FocusText(element: 7);
    var asked = _questions.Count;

    _tracker.ExpectChange();
    Assert.Equal([FieldState.Unknown], _recorder.TakeStates());
    Assert.Equal(asked, _questions.Count);
    Assert.Equal(FocusTracker.MoveTime, _tracker.TimeToNextCheck);

    Pass(FocusTracker.MoveTime);
    Assert.Equal(asked + 1, _questions.Count);
    Answer(element: 7);
    Assert.Equal([FieldState.Text], _recorder.TakeStates());

    // A slow program moves only now.
    Pass(FocusTracker.CheckInterval);
    Answer(element: 8, isPassword: true);
    Assert.Equal([FieldState.Password], _recorder.TakeStates());
  }

  [Fact]
  [Trait("Requirement", "FR-64")]
  public void ExpectChange_WindowIsTheField_ReportsNothing()
  {
    FocusText(element: 0);

    _tracker.ExpectChange();

    Assert.Empty(_recorder.Changes);
  }

  [Theory]
  [InlineData("SnippingTool")]
  [InlineData("snippingtool")]
  [InlineData("ScreenClippingHost")]
  [InlineData("ScreenSketch")]
  [Trait("Requirement", "FR-67")]
  public void Look_SnippingWindowAndBack_NamesTheSameFieldAtOnce(string process)
  {
    FocusText(element: 7);

    // Windows has no focused window for a moment.
    _system.LoseFocus();
    _tracker.HandleEvent(0, isWindowItself: true);
    Assert.Equal((new(Browser, 7), FieldState.Unknown), (Last.Field, Last.State));

    _system.Focus(Snipping, new() { ProcessName = process });
    _tracker.HandleEvent(Snipping, isWindowItself: true);
    Answer(element: 9);
    Assert.True(Last.IsSnippingWindow);
    _recorder.Changes.Clear();

    _system.Focus(Browser);
    _tracker.HandleEvent(Browser, isWindowItself: true);
    Answer(element: 7);

    Assert.All(_recorder.Changes, change => Assert.Equal(new(Browser, 7), change.Field));
    Assert.All(_recorder.Changes, change => Assert.False(change.IsSnippingWindow));
    Assert.Equal([FieldState.Unknown, FieldState.Text], _recorder.TakeStates());
  }

  /// <summary>
  /// Windows gives the foreground to the top window, and the program then moves the focus into its field.
  /// </summary>
  [Fact]
  [Trait("Requirement", "FR-67")]
  public void Look_TopWindowBeforeTheFieldAfterSnipping_NamesOnlyTheOldField()
  {
    ReturnToTheTopWindow();
    Pass(TimeSpan.FromMilliseconds(100));

    Assert.Equal([FieldState.Unknown], _recorder.TakeStates());
    Assert.Equal((new FieldIdentity(Browser, 7), false), (_tracker.Current.Field, _tracker.Current.IsSnippingWindow));

    _system.Focus(Browser);
    _tracker.HandleEvent(Browser, isWindowItself: true);
    Answer(element: 7);

    Assert.Equal((new FieldIdentity(Browser, 7), FieldState.Text), (_tracker.Current.Field, _tracker.Current.State));
    Assert.All(_recorder.Changes, change => Assert.Equal(new(Browser, 7), change.Field));

    // The next time without a screenshot it is another field at once.
    _system.FocusTopOf(Browser);
    _tracker.HandleEvent(Browser + 1000, isWindowItself: true);
    Assert.Equal(new(Browser + 1000), Last.Field);
  }

  [Fact]
  [Trait("Requirement", "FR-67")]
  [Trait("Requirement", "AL-4")]
  public void RunDue_FocusStaysInTheTopWindowAfterSnipping_IsAnotherField()
  {
    ReturnToTheTopWindow();

    // Repeated events do not make the time longer.
    _time.Advance(200);
    _tracker.HandleEvent(Browser + 1000, isWindowItself: false);
    Pass(FocusTracker.ReturnPatience - TimeSpan.FromMilliseconds(200));

    Assert.Equal((new FieldIdentity(Browser + 1000), FieldState.Unknown), (Last.Field, Last.State));
    Answer(element: 0);
    Assert.Equal((new FieldIdentity(Browser + 1000), FieldState.Text), (Last.Field, Last.State));
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  [Trait("Requirement", "FR-67")]
  [Trait("Requirement", "AL-4")]
  public void Look_AnotherWindowAfterSnipping_IsAnotherFieldAtOnce(bool isTopWindow)
  {
    FocusSnippingWindow();

    if (isTopWindow)
    {
      _system.FocusTopOf(Other);
    }
    else
    {
      _system.Focus(Other);
    }

    _tracker.HandleEvent(Other, isWindowItself: true);

    Assert.Equal(new(isTopWindow ? Other + 1000 : Other), Last.Field);
  }

  [Fact]
  [Trait("Requirement", "SEC-5")]
  public void RunDue_NoWindowForLonger_ForgetsTheField()
  {
    FocusText(element: 7);
    _system.LoseFocus();

    Pass(FocusTracker.CheckInterval);
    Pass(FocusTracker.EmptyPatience);
    Pass(FocusTracker.EmptyPatience);

    Assert.Equal(2, _recorder.Changes.Count);
    Assert.Equal(FocusSnapshot.Unknown, Last);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Look_WindowDisappears_IsUnknown()
  {
    _system.Focus(Browser);
    _system.Destroy(Browser);

    _tracker.HandleEvent(Browser, isWindowItself: true);
    Pass(FocusTracker.EmptyPatience);

    Assert.All(_recorder.Changes, change => Assert.Equal(FocusSnapshot.Unknown, change));
    Assert.Equal(0, _questions.Count);
  }

  [Fact]
  [Trait("Requirement", "FR-70")]
  [Trait("Requirement", "FR-73")]
  public void RunDue_EveryCheck_ReportsTheLayoutWithItsTime()
  {
    FocusText(element: 7);
    _recorder.Readings.Clear();

    Pass(FocusTracker.CheckInterval);
    _layouts.Active = FakeLayoutSystem.Russian;
    Pass(FocusTracker.CheckInterval);

    Assert.Equal(
      [ActiveLayout.Working(Language.English), ActiveLayout.Working(Language.Russian)],
      _recorder.Readings.Select(reading => reading.Active));
    Assert.Equal(_time.GetTimestamp(), _recorder.Readings.Last().ObservedAt);
    Assert.Equal(ActiveLayout.Working(Language.Russian), _tracker.Current.Layout);
    Assert.Empty(_recorder.Changes);
    Assert.True(FocusTracker.CheckInterval < TimeSpan.FromMilliseconds(300));
  }

  [Fact]
  [Trait("Requirement", "FR-6")]
  public void RunDue_NewLayoutIsOn_ReadsItAtOnce()
  {
    FocusText(element: 7);
    _recorder.Readings.Clear();
    _layouts.Installed.Add(FakeLayoutSystem.German);
    _layouts.Active = FakeLayoutSystem.German;

    Pass(FocusTracker.CheckInterval);

    Assert.Equal(3, Assert.Single(_recorder.Layouts).Installed.Count);
    Assert.Equal("00000407", Assert.Single(_recorder.Readings).Installed?.Id.Value);
  }

  [Fact]
  [Trait("Requirement", "NFR-2")]
  public void RunDue_LayoutCannotBeRead_AsksTheRegistryRarely()
  {
    FocusText(element: 7);
    const int unknown = 0x01010101;
    _layouts.Installed.Add(unknown);
    _layouts.Active = unknown;
    Pass(FocusTracker.CheckInterval);
    var before = _layouts.FindCount;

    for (var i = 0; i < 20; i++)
    {
      Pass(FocusTracker.CheckInterval);
    }

    // The slow check does it every 600 ms at most, and a needed refresh once a second.
    Assert.InRange(_layouts.FindCount - before, 0, 12);
  }

  [Fact]
  [Trait("Requirement", "FR-1")]
  public void ChangeSettings_OtherLayoutChosen_ReportsIt()
  {
    _layouts.Installed.Add(FakeLayoutSystem.Dvorak);
    Assert.True(LayoutId.TryCreate("00010409", out var dvorak));
    Assert.True(LayoutSettings.TryCreate(null, dvorak, out var settings));

    _tracker.ChangeSettings(settings);

    Assert.Equal(dvorak, Assert.Single(_recorder.Layouts).English.Layout?.Id);
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void Forget_AfterAnError_StartsAgain()
  {
    FocusText(element: 7);

    _tracker.Forget();
    Assert.Equal(FocusSnapshot.Unknown.Field, Last.Field);
    Pass(FocusTracker.CheckInterval);
    Answer(element: 7);

    Assert.Equal([FieldState.Unknown, FieldState.Unknown, FieldState.Text], _recorder.TakeStates());
  }

  [Fact]
  [Trait("Requirement", "FR-70")]
  public void ExpectLayoutChange_ProgramFollowsLater_IsReadAtOnceAndOftenForAMoment()
  {
    FocusText(element: 7);
    _recorder.Readings.Clear();

    _tracker.ExpectLayoutChange();
    Assert.Equal(Language.English, Assert.Single(_recorder.Readings).Active.Language);

    _layouts.Active = FakeLayoutSystem.Russian;
    Assert.InRange(_tracker.TimeToNextCheck, TimeSpan.Zero, FocusTracker.LayoutInterval);
    Pass(FocusTracker.LayoutInterval);
    Assert.Equal(Language.Russian, _recorder.Readings.Last().Active.Language);

    // Afterwards only the regular check is left.
    Pass(FocusTracker.LayoutTime);
    Pass(FocusTracker.LayoutInterval);
    Pass(FocusTracker.CheckInterval);
    _recorder.Readings.Clear();
    for (var time = TimeSpan.Zero; time < FocusTracker.CheckInterval; time += FocusTracker.LayoutInterval)
    {
      Pass(FocusTracker.LayoutInterval);
    }

    Assert.Single(_recorder.Readings);
  }

  [Fact]
  [Trait("Requirement", "FR-70")]
  public void ExpectLayoutChange_NoWindow_ReadsNothing()
  {
    _tracker.RunDue();
    _recorder.Readings.Clear();

    _tracker.ExpectLayoutChange();
    Pass(FocusTracker.LayoutInterval);

    Assert.Empty(_recorder.Readings);
  }

  [Theory]
  [InlineData("EXCEL")]
  [InlineData("excel")]
  [Trait("Requirement", "FR-68")]
  public void Look_GridAndEditorOfACell_AreTextAtOnceWithoutAQuestion(string process)
  {
    FocusCell(Grid, "EXCEL7", process);
    Assert.Equal((new(Grid), new CellPlace(Workbook, IsEditor: false)), (Last.Field, Last.Cell));

    FocusCell(Editor, "EXCEL6", process);
    Assert.Equal((new(Editor), new CellPlace(Workbook, IsEditor: true)), (Last.Field, Last.Cell));

    FocusCell(Grid, "EXCEL7", process);
    Pass(FocusTracker.SlowInterval);

    Assert.Equal([FieldState.Text, FieldState.Text, FieldState.Text], _recorder.TakeStates());
    Assert.Equal(0, _questions.Count);
  }

  [Fact]
  [Trait("Requirement", "FR-68")]
  public void ExpectChange_Cell_ReportsNothing()
  {
    FocusCell(Grid, "EXCEL7");
    _recorder.Changes.Clear();

    // Enter, Tab or a click, and the event for another cell of the same grid.
    _tracker.ExpectChange();
    _tracker.HandleEvent(Grid, isWindowItself: false);
    Pass(FocusTracker.MoveTime);

    Assert.Empty(_recorder.Changes);
    Assert.Equal(0, _questions.Count);
  }

  [Fact]
  [Trait("Requirement", "FR-71")]
  [Trait("Requirement", "FR-68")]
  public void Look_CellOfAnElevatedExcel_IsElevated()
  {
    _system.Focus(
      Grid, new() { ProcessName = "EXCEL", FocusedClass = "EXCEL7", IsElevated = true }, Workbook);

    _tracker.HandleEvent(Grid, isWindowItself: true);

    Assert.Equal([FieldState.Elevated], _recorder.TakeStates());
  }

  [Theory]
  [InlineData("editor", "EXCEL6")]
  [InlineData("EXCEL", "EXCEL<")]
  [InlineData("EXCEL", "XLMAIN")]
  [InlineData(null, "EXCEL7")]
  [Trait("Requirement", "SEC-4")]
  [Trait("Requirement", "FR-68")]
  public void Look_WindowIsNoCell_IsAskedLikeAnyOther(string? process, string focusedClass)
  {
    FocusCell(Editor, focusedClass, process);

    Assert.Equal(1, _questions.Count);
    Answer(element: 0);

    Assert.All(_recorder.Changes, change => Assert.Null(change.Cell));
    Assert.Equal([FieldState.Unknown, FieldState.Text], _recorder.TakeStates());
  }

  [Fact]
  [Trait("Requirement", "FR-68")]
  public void Look_AnotherWindowAfterACell_HasNoCell()
  {
    FocusCell(Editor, "EXCEL6");

    _system.Focus(Browser);
    _tracker.HandleEvent(Browser, isWindowItself: true);
    Answer(element: 7);

    Assert.Null(Last.Cell);
  }

  /// <summary>With and without the moment in which only the top window has the focus.</summary>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  [Trait("Requirement", "FR-67")]
  [Trait("Requirement", "FR-68")]
  public void Look_SnippingWindowAndBackToACell_NamesTheSameField(bool isTopWindowFirst)
  {
    FocusCell(Editor, "EXCEL6");
    var before = Last;
    _system.LoseFocus();
    _tracker.HandleEvent(0, isWindowItself: true);
    _system.Focus(Snipping, new() { ProcessName = "SnippingTool" });
    _tracker.HandleEvent(Snipping, isWindowItself: true);
    Assert.Equal((true, null), (Last.IsSnippingWindow, Last.Cell));
    _recorder.Changes.Clear();

    if (isTopWindowFirst)
    {
      FocusCell(Workbook, "XLMAIN");
    }

    FocusCell(Editor, "EXCEL6");

    Assert.All(_recorder.Changes, change => Assert.Equal(new(Editor), change.Field));
    Assert.Equal(before, Last);
  }

  /// <summary>Chrome reports another suggestion after almost every letter, and the field if there are none.</summary>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  [Trait("Requirement", "FR-64")]
  [Trait("Requirement", "FR-13")]
  public void Receive_SuggestionsOfTheField_KeepTheField(bool isByEvent)
  {
    FocusSearchField();

    foreach (var suggestion in new long[] { 20, 21, 22 })
    {
      Move(isByEvent);
      Answer(suggestion, role: FieldRole.Suggestion);
    }

    Move(isByEvent);
    Answer(element: 7, role: FieldRole.FieldWithSuggestions);

    Assert.Empty(_recorder.Changes);
    Assert.Equal((new FieldIdentity(Browser, 7), FieldState.Text), (_tracker.Current.Field, _tracker.Current.State));
  }

  [Fact]
  [Trait("Requirement", "FR-64")]
  public void Receive_SuggestionInAPlainField_GivesItSuggestions()
  {
    FocusText(element: 7);
    Pass(FocusTracker.SlowInterval);
    Answer(element: 20, role: FieldRole.Suggestion);
    Pass(FocusTracker.SlowInterval);
    Answer(element: 7);

    Move(isByEvent: true);
    Answer(element: 21, role: FieldRole.Suggestion);

    Assert.Empty(_recorder.Changes);
  }

  [Theory]
  [InlineData(8, true, FieldRole.Other, FieldState.Password)]
  [InlineData(20, true, FieldRole.Suggestion, FieldState.Password)]
  [InlineData(7, true, FieldRole.FieldWithSuggestions, FieldState.Password)]
  [InlineData(8, false, FieldRole.Other, FieldState.Text)]
  [InlineData(8, false, FieldRole.FieldWithSuggestions, FieldState.Text)]
  [Trait("Requirement", "SEC-4")]
  [Trait("Requirement", "FR-64")]
  public void HandleEvent_AnotherFieldAfterSuggestions_IsReportedWithTheAnswer(
    long element, bool isPassword, object role, FieldState expected)
  {
    FocusSearchField();
    var asked = _questions.Count;

    _tracker.HandleEvent(Browser, isWindowItself: false);
    Assert.Equal(asked + 1, _questions.Count);
    Assert.Empty(_recorder.Changes);
    Answer(element, isPassword, (FieldRole)role);

    var change = Assert.Single(_recorder.Changes);
    Assert.Equal((new(Browser, element), expected), (change.Field, change.State));
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void HandleEvent_AnswerFromBeforeTheMove_IsAskedAgain()
  {
    FocusSearchField();
    _tracker.HandleEvent(Browser, isWindowItself: false);
    Answer(element: 7, role: FieldRole.FieldWithSuggestions);
    var asked = _questions.Count;

    Pass(FocusTracker.CheckInterval);
    Assert.Equal(asked + 1, _questions.Count);
    Answer(element: 8, isPassword: true);

    Assert.Equal([FieldState.Password], _recorder.TakeStates());
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void HandleEvent_RepeatedDuringAQuestion_KeepsTheQuestionAndAsksAgainAfterIt()
  {
    FocusSearchField();
    _tracker.HandleEvent(Browser, isWindowItself: false);
    var (question, asked) = (_questions.Last, _questions.Count);

    for (var i = 0; i < 20; i++)
    {
      _tracker.HandleEvent(Browser, isWindowItself: false);
    }

    Assert.Equal(asked, _questions.Count);
    _tracker.Receive(question, new(FieldAnswerKind.Field, 20, Role: FieldRole.Suggestion));
    Assert.Equal(asked + 1, _questions.Count);
    Assert.Empty(_recorder.Changes);

    Answer(element: 8, isPassword: true);
    Assert.Equal([FieldState.Password], _recorder.TakeStates());
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void Receive_AnotherFieldFromBeforeTheLastMove_IsUnknownUntilTheNextAnswer()
  {
    FocusSearchField();
    _tracker.HandleEvent(Browser, isWindowItself: false);
    _tracker.HandleEvent(Browser, isWindowItself: false);

    Answer(element: 8);
    Answer(element: 9, isPassword: true);

    Assert.Equal([FieldState.Unknown, FieldState.Password], _recorder.TakeStates());
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  [Trait("Requirement", "SEC-4")]
  public void RunDue_NoUsefulAnswerAfterAMoveInSuggestions_IsUnknownAfterTheTime(bool isHanging)
  {
    FocusSearchField();

    _tracker.HandleEvent(Browser, isWindowItself: false);
    Answer(isHanging ? FieldAnswerKind.Hanging : FieldAnswerKind.Nothing);
    Pass(FocusTracker.CheckInterval);
    Assert.Empty(_recorder.Changes);

    // Further events do not make the time longer.
    _tracker.HandleEvent(Browser, isWindowItself: false);
    Pass(FocusTracker.AnswerPatience - FocusTracker.CheckInterval);

    Assert.Equal([FieldState.Unknown], _recorder.TakeStates());
  }

  [Fact]
  [Trait("Requirement", "FR-64")]
  public void RunDue_FastEventsWithAnswers_KeepTheFieldKnown()
  {
    FocusSearchField();

    for (var i = 0; i < 60; i++)
    {
      // The second event always comes while the question of the first one is open.
      _tracker.HandleEvent(Browser, isWindowItself: false);
      Pass(TimeSpan.FromMilliseconds(25));
      _tracker.HandleEvent(Browser, isWindowItself: false);
      Pass(TimeSpan.FromMilliseconds(25));
      Answer(element: 20 + i, role: FieldRole.Suggestion);
    }

    Assert.Empty(_recorder.Changes);
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void Receive_ChromiumNamesOnlyTheWindowAfterAMove_WaitsForTheField()
  {
    _system.Focus(Browser, new() { FocusedClass = "Chrome_WidgetWin_1" });
    _tracker.HandleEvent(Browser, isWindowItself: true);
    Answer(element: 7, role: FieldRole.FieldWithSuggestions);
    _recorder.Changes.Clear();

    _tracker.HandleEvent(Browser, isWindowItself: false);
    Answer(element: 0);
    Pass(FocusTracker.CheckInterval);
    Answer(element: 8, isPassword: true);

    Assert.Equal([FieldState.Unknown, FieldState.Password], _recorder.TakeStates());
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  [Trait("Requirement", "FR-64")]
  public void ExpectChange_FieldWithSuggestions_IsUnknownAndTheNextSuggestionIsAnotherField()
  {
    FocusSearchField();

    _tracker.ExpectChange();
    _tracker.HandleEvent(Browser, isWindowItself: false);
    Assert.Equal([FieldState.Unknown], _recorder.TakeStates());

    Answer(element: 20, role: FieldRole.Suggestion);
    Assert.Equal((new(Browser, 20), FieldState.Text), (Last.Field, Last.State));
    _recorder.Changes.Clear();

    // From now on the list keeps this identity.
    Move(isByEvent: true);
    Answer(element: 21, role: FieldRole.Suggestion);
    Assert.Empty(_recorder.Changes);
  }

  [Fact]
  [Trait("Requirement", "FR-64")]
  public void HandleEvent_AnotherWindowAfterSuggestions_IsAnotherField()
  {
    FocusSearchField();

    _system.Focus(Other);
    _tracker.HandleEvent(Other, isWindowItself: true);
    Assert.Equal((new(Other), FieldState.Unknown), (Last.Field, Last.State));
    Answer(element: 20, role: FieldRole.Suggestion);

    Assert.Equal((new(Other, 20), FieldState.Text), (Last.Field, Last.State));
  }

  /// <summary>Such a window counts as text after a time, but nothing is known about its field.</summary>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  [Trait("Requirement", "SEC-4")]
  [Trait("Requirement", "FR-64")]
  public void Look_WindowWithoutAnswersAfterSuggestions_HasNoSuggestions(bool isByEvent)
  {
    FocusSearchField();
    _system.Focus(Other);
    _tracker.HandleEvent(Other, isWindowItself: true);
    Answer(FieldAnswerKind.Nothing);
    Pass(FocusTracker.AnswerPatience);
    Answer(FieldAnswerKind.Nothing);
    Assert.Equal([FieldState.Unknown, FieldState.Text], _recorder.TakeStates());

    if (isByEvent)
    {
      _tracker.HandleEvent(Other, isWindowItself: false);
      Assert.Equal([FieldState.Unknown], _recorder.TakeStates());
    }
    else
    {
      Pass(FocusTracker.SlowInterval);
      Answer(element: 20, role: FieldRole.Suggestion);
      Assert.Equal(new(Other, 20), Assert.Single(_recorder.Changes).Field);
    }
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void HandleEvent_AnotherWindowOfTheProgramItself_IsUnknown()
  {
    FocusSearchField();

    _tracker.HandleEvent(Browser + 1000, isWindowItself: true);

    Assert.Equal([FieldState.Unknown], _recorder.TakeStates());
  }

  /// <summary>Tab in such a window is not reported, so a list must not be taken for the field before it.</summary>
  [Fact]
  [Trait("Requirement", "FR-64")]
  public void Receive_SuggestionInAFieldThatIsTheWindow_IsAnotherField()
  {
    FocusText(element: 0);
    Pass(FocusTracker.SlowInterval);

    Answer(element: 20, role: FieldRole.Suggestion);

    Assert.Equal(new(Browser, 20), Assert.Single(_recorder.Changes).Field);
  }

  private void FocusSearchField()
  {
    FocusText(element: 7);
    Pass(FocusTracker.SlowInterval);
    Answer(element: 7, role: FieldRole.FieldWithSuggestions);
    Assert.Empty(_recorder.Changes);
  }

  /// <summary>The focus moves inside of the window, with an event or without one.</summary>
  private void Move(bool isByEvent)
  {
    if (isByEvent)
    {
      _tracker.HandleEvent(Browser, isWindowItself: false);
      Assert.Equal(FieldState.Text, _tracker.Current.State);
    }
    else
    {
      Pass(FocusTracker.SlowInterval);
    }
  }

  private void FocusCell(nint window, string focusedClass, string? process = "EXCEL")
  {
    _system.Focus(window, new() { ProcessName = process, TopClass = "XLMAIN", FocusedClass = focusedClass }, Workbook);
    _tracker.HandleEvent(window, isWindowItself: true);
  }

  private void FocusText(long element)
  {
    _system.Focus(Browser);
    _tracker.HandleEvent(Browser, isWindowItself: true);
    Answer(element);
    _tracker.RunDue();

    // The time after a change, in which the question is repeated more often.
    Pass(TimeSpan.FromSeconds(2));
    Answer(element);
    Assert.Equal(FieldState.Text, Last.State);
    _recorder.Changes.Clear();
  }

  private void FocusSnippingWindow()
  {
    FocusText(element: 7);
    _system.Focus(Snipping, new() { ProcessName = "SnippingTool" });
    _tracker.HandleEvent(Snipping, isWindowItself: true);
    Assert.True(Last.IsSnippingWindow);
    _recorder.Changes.Clear();
  }

  private void ReturnToTheTopWindow()
  {
    FocusSnippingWindow();
    _system.FocusTopOf(Browser);
    _tracker.HandleEvent(Browser + 1000, isWindowItself: true);
  }

  private void Pass(TimeSpan span)
  {
    _time.Advance((int)span.TotalMilliseconds);
    _tracker.RunDue();
  }

  private void AnswerCursor(
    long question, long element = 7, bool isPassword = false, CursorPlace place = CursorPlace.LineStart) =>
    _tracker.ReceiveCursor(question, new(FieldAnswerKind.Field, element, isPassword, Cursor: place));

  private void Answer(long element, bool isPassword = false, FieldRole role = FieldRole.Other) =>
    _tracker.Receive(_questions.Last, new(FieldAnswerKind.Field, element, isPassword, role));

  private void Answer(FieldAnswerKind kind) => _tracker.Receive(_questions.Last, new(kind));

  private sealed class Questions(FocusRecorder recorder) : IFieldQuestions
  {
    /// <summary>How many changes had been reported when the last question was asked.</summary>
    public int ReportsAtLastQuestion { get; private set; }

    public int Count { get; private set; }

    public long Last { get; private set; }

    public nint Window { get; private set; }

    public void Ask(long question, nint window)
    {
      Count++;
      ReportsAtLastQuestion = recorder.Changes.Count;
      (Last, Window) = (question, window);
    }
  }
}
