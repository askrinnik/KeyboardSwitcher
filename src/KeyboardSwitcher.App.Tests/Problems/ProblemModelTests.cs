using KeyboardSwitcher.App.Messages;
using KeyboardSwitcher.App.Offers;
using KeyboardSwitcher.App.Problems;
using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.App.Tests.SettingsPages;
using KeyboardSwitcher.App.Tests.Tray;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Tests.Problems;

public sealed class ProblemModelTests : IDisposable
{
  private static readonly InterfaceTexts Texts = InterfaceTexts.For(InterfaceLanguage.English);

  private readonly TimerClock _clock = new();
  private readonly List<ProblemPlace> _opened = [];
  private readonly SettingsDesk _desk = new();
  private readonly MessageCorner _corner;
  private readonly ProblemModel _model;
  private bool _isScreenFree = true;
  private bool _isSettingsOpen;

  public ProblemModelTests()
  {
    _corner = new(() => _isScreenFree);
    _model = new(_desk.Changes, _opened.Add, () => _isSettingsOpen, _corner, action => action(), _clock);
  }

  public void Dispose() => _model.Dispose();

  [Fact]
  [Trait("Requirement", "FR-101")]
  public void Report_Problem_IsInTheMenuAtOnceAndInTheWindowAfterAMoment()
  {
    _model.Report(ProgramProblem.PuntoSwitcherRunning);
    Assert.Equal([ProgramProblem.PuntoSwitcherRunning], _model.Open);
    Assert.False(_model.IsWindowShown);

    Assert.True(_clock.RunNext());

    Assert.True(_model.IsWindowShown);
    Assert.Equal(
      (Texts.ProblemPuntoSwitcher, Texts.ProblemPuntoSwitcherText, true, Texts.AutostartOpenPage),
      (_model.Title, _model.Text, _model.HasAccept, _model.AcceptName));
    Assert.Equal([ProblemModel.SettleTime, ProblemModel.ShowTime], _clock.Pauses);
  }

  /// <summary>For example the layouts at the logon.</summary>
  [Fact]
  [Trait("Requirement", "FR-6")]
  public void Solve_BeforeTheWindow_TellsNothing()
  {
    _model.Report(ProgramProblem.LayoutRemoved);

    _model.Solve(ProgramProblem.LayoutRemoved);

    Assert.Empty(_model.Open);
    Assert.False(_clock.RunNext());
  }

  [Fact]
  [Trait("Requirement", "FR-6")]
  public void Solve_WhileTheWindowIsOpen_ClosesIt()
  {
    Show(ProgramProblem.LayoutRemoved);

    _model.Solve(ProgramProblem.LayoutRemoved);

    AssertNothing();
  }

  [Fact]
  [Trait("Requirement", "FR-6")]
  public void Report_SolvedAndBack_IsToldAgain()
  {
    Show(ProgramProblem.LayoutRemoved);
    _model.Decline.Execute(null);
    _model.Solve(ProgramProblem.LayoutRemoved);

    Show(ProgramProblem.LayoutRemoved);

    Assert.Equal(Texts.ProblemLayoutRemoved, _model.Title);
  }

  [Fact]
  [Trait("Requirement", "FR-101")]
  public void Report_ManyProblems_MakeOneWindowWithTheMostImportant()
  {
    foreach (var problem in Enum.GetValues<ProgramProblem>())
    {
      _model.Report(problem);
    }

    _clock.RunNext();

    Assert.Equal(Texts.ProblemHookNotInstalled, _model.Title);
    Assert.EndsWith(Texts.ProblemOthers(8), _model.Text, StringComparison.Ordinal);
    Assert.Equal(Enum.GetValues<ProgramProblem>().Order(), _model.Open.Order());

    // No window follows, neither after the answer nor later.
    _model.Decline.Execute(null);
    Assert.False(_model.IsWindowShown);
    Assert.Equal(8, _model.Open.Count);
    Assert.False(_clock.RunNext());
  }

  /// <summary>The window must not change under the mouse, and a problem that was told already must not come again.</summary>
  [Fact]
  [Trait("Requirement", "FR-101")]
  public void Report_WindowIsOpenOrWasClosedByTime_KeepsWhatIsToldAndTellsOnlyTheNewOne()
  {
    Show(ProgramProblem.HookNotInstalled);
    _model.Report(ProgramProblem.RulesInConflict);
    Assert.Equal(Texts.ProblemHookNotInstalled, _model.Title);
    Assert.EndsWith(Texts.ProblemOthers(1), _model.Text, StringComparison.Ordinal);

    Assert.True(_clock.RunNext());
    Assert.False(_model.IsWindowShown);
    Assert.False(_clock.RunNext());
    Assert.Equal([ProgramProblem.HookNotInstalled, ProgramProblem.RulesInConflict], _model.Open);

    Show(ProgramProblem.PuntoSwitcherRunning);
    Assert.Equal(Texts.ProblemPuntoSwitcher, _model.Title);
  }

  [Fact]
  [Trait("Requirement", "FR-71")]
  public void Report_FullScreenProgram_WaitsForItsEnd()
  {
    _isScreenFree = false;
    _model.Report(ProgramProblem.SettingsNotLoaded);
    Assert.True(_clock.RunNext());
    Assert.Equal((false, 1), (_model.IsWindowShown, _model.Open.Count));

    _isScreenFree = true;
    Assert.True(_clock.RunNext());

    Assert.True(_model.IsWindowShown);
    Assert.Equal([ProblemModel.SettleTime, ProblemModel.RetryTime, ProblemModel.ShowTime], _clock.Pauses);
  }

  [Fact]
  [Trait("Requirement", "FR-54")]
  [Trait("Requirement", "FR-101")]
  public void Report_OfferIsOpen_WaitsUntilItIsAnswered()
  {
    var offers = CreateOffers();
    offers.Offer("Git");
    _model.Report(ProgramProblem.PuntoSwitcherRunning);

    // The offer has a clock of its own, so this is the time of the problem.
    Assert.True(_clock.RunNext());
    Assert.Equal((true, false), (offers.IsWindowShown, _model.IsWindowShown));

    offers.Decline.Execute(null);
    Assert.True(_clock.RunNext());
    Assert.Equal((false, true), (offers.IsWindowShown, _model.IsWindowShown));
  }

  [Fact]
  [Trait("Requirement", "FR-54")]
  [Trait("Requirement", "FR-101")]
  public void Offer_ProblemIsOpen_IsOnlyInTheMenu()
  {
    Show(ProgramProblem.PuntoSwitcherRunning);
    var offers = CreateOffers();

    offers.Offer("Git");

    Assert.Equal((true, false, true), (offers.IsOpen, offers.IsWindowShown, _model.IsWindowShown));
  }

  [Theory]
  [InlineData(ProgramProblem.LayoutRemoved, ProblemPlace.Layouts)]
  [InlineData(ProgramProblem.LayoutNotChosen, ProblemPlace.Layouts)]
  [InlineData(ProgramProblem.RulesInConflict, ProblemPlace.Rules)]
  [InlineData(ProgramProblem.SettingsNotLoaded, ProblemPlace.Settings)]
  [InlineData(ProgramProblem.SettingsIncomplete, ProblemPlace.Settings)]
  [InlineData(ProgramProblem.PuntoSwitcherRunning, ProblemPlace.StartupPage)]
  [Trait("Requirement", "FR-6")]
  [Trait("Requirement", "FR-101")]
  public void Accept_ProblemWithAPlace_OpensItAndCloses(ProgramProblem problem, object place)
  {
    Show(problem);

    _model.Accept.Execute(null);

    Assert.Equal(place, Assert.Single(_opened));
    AssertNothing();
  }

  [Theory]
  [InlineData(ProgramProblem.DataNotLoaded)]
  [InlineData(ProgramProblem.HookNotInstalled)]
  [InlineData(ProgramProblem.SettingsNotSaved)]
  [Trait("Requirement", "CFG-1")]
  public void Decline_ProblemWithoutAPlace_ClosesForGood(ProgramProblem problem)
  {
    Show(problem);
    Assert.False(_model.HasAccept);

    _model.Decline.Execute(null);

    Assert.Empty(_opened);
    AssertNothing();
  }

  /// <summary>The settings window shows these itself.</summary>
  [Theory]
  [InlineData(ProgramProblem.SettingsNotSaved, false)]
  [InlineData(ProgramProblem.LayoutNotChosen, false)]
  [InlineData(ProgramProblem.HookNotInstalled, true)]
  [Trait("Requirement", "FR-2")]
  [Trait("Requirement", "CFG-1")]
  public void Report_SettingsWindowIsOpen_TellsOnlyWhatIsNotThere(ProgramProblem problem, bool isTold)
  {
    _isSettingsOpen = true;

    _model.Report(problem);
    _clock.RunNext();

    Assert.Equal(isTold, _model.IsWindowShown);
    Assert.Equal([problem], _model.Open);
  }

  [Fact]
  [Trait("Requirement", "FR-81")]
  public void Changed_Language_TranslatesTheOpenMessage()
  {
    Show(ProgramProblem.HookNotInstalled);

    _desk.Changes.Show(_desk.Saved with { InterfaceLanguage = InterfaceLanguage.Russian });

    Assert.Equal("Нет доступа к клавиатуре", _model.Title);
  }

  [Fact]
  [Trait("Requirement", "FR-101")]
  public void Dispose_OpenProblem_EndsForGood()
  {
    Show(ProgramProblem.HookNotInstalled);

    _model.Dispose();
    _model.Report(ProgramProblem.PuntoSwitcherRunning);

    AssertNothing();
  }

  private RuleOfferModel CreateOffers() =>
    new(_desk.Changes, _ => { }, _corner, action => action(), new TimerClock());

  private void Show(ProgramProblem problem)
  {
    _model.Report(problem);
    Assert.True(_clock.RunNext());
    Assert.True(_model.IsWindowShown);
  }

  private void AssertNothing()
  {
    Assert.Equal((false, "", ""), (_model.IsWindowShown, _model.Title, _model.Text));
    Assert.Empty(_model.Open);
    Assert.False(_clock.RunNext());
  }
}
