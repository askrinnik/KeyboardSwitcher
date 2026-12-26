using System.Runtime.CompilerServices;
using KeyboardSwitcher.App.Offers;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Tests.SettingsPages;
using KeyboardSwitcher.App.Tests.Tray;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Tests.Offers;

public sealed class RuleOfferModelTests
{
  private static readonly InterfaceTexts Texts = InterfaceTexts.For(InterfaceLanguage.English);

  private readonly TimerClock _clock = new();
  private readonly List<WordRule> _opened = [];
  private bool _isScreenFree = true;

  [Fact]
  [Trait("Requirement", "FR-54")]
  public void Accept_Offer_AddsTheRuleAndCloses() => InterfaceThread.Run(() =>
  {
    var (model, desk) = Create();
    model.Offer("Git");
    Assert.Equal((true, true), (model.IsOpen, model.IsWindowShown));
    Assert.Equal(
      (Texts.OfferTitle("Git"), Texts.OfferAdd, Texts.OfferDecline), (model.Title, model.AcceptName, model.DeclineName));

    model.Accept.Execute(null);
    ViewPicture.WaitFor(model.LastAccept);

    Assert.Equal([.. WordRuleSet.DefaultRules, RulesSectionTests.CreateRule("Git")], desk.Saved.WordRules);
    AssertClosed(model);
  });

  [Fact]
  [Trait("Requirement", "FR-54")]
  [Trait("Requirement", "SEC-3")]
  public void Decline_Offer_SavesNothing() => InterfaceThread.Run(() =>
  {
    var (model, desk) = Create();
    model.Offer("Git");

    model.Decline.Execute(null);

    AssertClosed(model);
    Assert.Equal(WordRuleSet.DefaultRules, desk.Saved.WordRules);
    Assert.False(_clock.RunNext());
  });

  [Fact]
  [Trait("Requirement", "FR-54")]
  public void Time_NoDecision_LeavesTheMenuAndThenForgets() => InterfaceThread.Run(() =>
  {
    var (model, _) = Create();
    model.Offer("Git");

    Assert.True(_clock.RunNext());
    Assert.Equal((true, false, Texts.MenuKeepWord("Git")), (model.IsOpen, model.IsWindowShown, model.MenuName));

    Assert.True(_clock.RunNext());
    AssertClosed(model);
    Assert.Equal([RuleOfferModel.WindowTime, RuleOfferModel.MenuTime], _clock.Pauses);
  });

  [Fact]
  [Trait("Requirement", "FR-54")]
  public void Hold_MouseOverTheWindow_GivesMoreTime() => InterfaceThread.Run(() =>
  {
    var (model, _) = Create();
    model.Offer("Git");

    model.Hold();
    model.Release();

    Assert.Equal([RuleOfferModel.WindowTime, RuleOfferModel.MenuTime, RuleOfferModel.WindowTime], _clock.Pauses);
    Assert.True(_clock.RunNext());
    Assert.False(model.IsWindowShown);
  });

  [Fact]
  [Trait("Requirement", "FR-54")]
  public void Offer_FullScreenProgram_IsOnlyInTheMenu() => InterfaceThread.Run(() =>
  {
    var (model, _) = Create();
    _isScreenFree = false;

    model.Offer("Git");

    Assert.Equal((true, false), (model.IsOpen, model.IsWindowShown));
    Assert.Equal([RuleOfferModel.MenuTime], _clock.Pauses);
  });

  /// <summary>Nobody must agree to a word that appears under the mouse at the moment of the click.</summary>
  [Fact]
  [Trait("Requirement", "FR-54")]
  public void Offer_WindowIsOpen_WaitsAndFollowsAfterAPause() => InterfaceThread.Run(() =>
  {
    var (model, desk) = Create();
    model.Offer("Git");
    model.Offer("second");
    model.Offer("third");
    Assert.Equal(Texts.OfferTitle("Git"), model.Title);

    model.Decline.Execute(null);
    Assert.False(model.IsOpen);
    model.Accept.Execute(null);

    Assert.True(_clock.RunNext());
    Assert.Equal((Texts.OfferTitle("third"), true), (model.Title, model.IsWindowShown));
    Assert.Equal(RuleOfferModel.PauseTime, _clock.Pauses[^2]);
    Assert.Equal(WordRuleSet.DefaultRules, desk.Saved.WordRules);
  });

  [Fact]
  [Trait("Requirement", "FR-54")]
  public void Offer_OldOneIsOnlyInTheMenu_TakesItsPlace() => InterfaceThread.Run(() =>
  {
    var (model, _) = Create();
    model.Offer("Git");
    _clock.RunNext();

    model.Offer("second");

    Assert.Equal((Texts.OfferTitle("second"), true), (model.Title, model.IsWindowShown));
  });

  [Fact]
  [Trait("Requirement", "FR-54")]
  [Trait("Requirement", "FR-58")]
  public void Offer_RuleExistsOrCannotMatch_ShowsNothing() => InterfaceThread.Run(() =>
  {
    var (model, _) = Create(RulesSectionTests.CreateRule("Git"));

    model.Offer("Git");
    model.Offer("two words");
    model.Offer("λ");

    AssertClosed(model);
  });

  [Fact]
  [Trait("Requirement", "FR-54")]
  [Trait("Requirement", "FR-58")]
  public void Accept_ConflictWithARule_OpensThatRule() => InterfaceThread.Run(() =>
  {
    var (model, desk) = Create();

    model.Offer("МЫ");
    Assert.Equal(
      (Texts.OfferConflictTitle("МЫ", "VS"), Texts.OfferOpenRule, Texts.OfferClose),
      (model.Title, model.AcceptName, model.DeclineName));
    model.Accept.Execute(null);

    Assert.Equal(WordRuleSet.DefaultRules, _opened);
    Assert.Equal(WordRuleSet.DefaultRules, desk.Saved.WordRules);
    AssertClosed(model);
  });

  [Fact]
  [Trait("Requirement", "FR-54")]
  [Trait("Requirement", "FR-84")]
  public void Changed_UserAddsTheSameRule_ClosesTheOffer() => InterfaceThread.Run(() =>
  {
    var (model, desk) = Create();
    model.Offer("Git");

    desk.Changes.Apply(settings =>
      settings with { WordRules = settings.WordRules.Add(RulesSectionTests.CreateRule("Git")) });

    AssertClosed(model);
  });

  [Fact]
  [Trait("Requirement", "FR-54")]
  [Trait("Requirement", "CFG-1")]
  public void Accept_SettingsCannotBeSaved_TellsIt() => InterfaceThread.Run(() =>
  {
    var (model, desk) = Create();
    desk.Error = SettingsSaveError.NoWriteAccess;
    model.Offer("Git");

    model.Accept.Execute(null);
    ViewPicture.WaitFor(model.LastAccept);

    Assert.Equal((false, true), (model.IsOpen, model.IsWindowShown));
    Assert.Equal((Texts.OfferNotSaved, Texts.SettingsNoWriteAccess), (model.Title, model.Text));
    Assert.DoesNotContain("Git", model.Title + model.Text, StringComparison.Ordinal);
    model.Decline.Execute(null);
    AssertClosed(model);
  });

  [Fact]
  [Trait("Requirement", "FR-54")]
  public void Dispose_OpenAndWaitingOffer_EndsForGood() => InterfaceThread.Run(() =>
  {
    var (model, _) = Create();
    model.Offer("Git");
    model.Offer("second");

    model.Dispose();
    model.Offer("third");

    AssertClosed(model);
    Assert.False(_clock.RunNext());
  });

  /// <summary>Not only hidden: a crash dump that Windows writes later must not have the word.</summary>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  [Trait("Requirement", "SEC-2")]
  [Trait("Requirement", "SEC-3")]
  public void Offer_Ends_NothingRefersToTheWordAnyMore(bool isDeclined) => InterfaceThread.Run(() =>
  {
    var (model, desk) = Create();
    var view = new RuleOfferView(model);
    ViewPicture.Arrange(view, "Light");
    var menu = new TrayMenu(new(desk.Changes, () => { }, () => { }, model));
    ViewPicture.Arrange(menu, "Light");

    var word = Show(model, view, menu);
    if (isDeclined)
    {
      model.Decline.Execute(null);
    }
    else
    {
      _clock.RunNext();
      _clock.RunNext();
    }

    ViewPicture.Update(view);
    ViewPicture.Update(menu);
    GC.Collect();
    GC.WaitForPendingFinalizers();
    GC.Collect();
    Assert.False(word.IsAlive);
    GC.KeepAlive(model);
    GC.KeepAlive(view);
    GC.KeepAlive(menu);
  });

  // Apart, because the caller would keep its variables alive.
  [MethodImpl(MethodImplOptions.NoInlining)]
  private static WeakReference Show(RuleOfferModel model, RuleOfferView view, TrayMenu menu)
  {
    var word = new string([.. "Secret"]);
    model.Offer(word);
    ViewPicture.Update(view);
    ViewPicture.Update(menu);
    Assert.Contains(word, model.Title, StringComparison.Ordinal);
    return new(word);
  }

  private static void AssertClosed(RuleOfferModel model) => Assert.Equal(
    (false, false, "", ""), (model.IsOpen, model.IsWindowShown, model.Title, model.MenuName));

  private (RuleOfferModel Model, SettingsDesk Desk) Create(params WordRule[] rules)
  {
    var desk = new SettingsDesk(rules: rules is [] ? null : rules);
    return (new(desk.Changes, _opened.Add, () => _isScreenFree, action => action(), _clock), desk);
  }
}
