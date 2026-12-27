using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

public sealed class RulesSectionTests
{
  private static readonly InterfaceTexts Texts = InterfaceTexts.For(InterfaceLanguage.English);

  private readonly List<RulePart> _focus = [];

  [Fact]
  [Trait("Requirement", "FR-59")]
  [Trait("Requirement", "FR-50")]
  public void Entries_NewInstallation_HaveVsAsAnOrdinaryRule() => InterfaceThread.Run(() =>
  {
    var (section, desk) = Create();

    var entry = Assert.Single(section.Entries);
    Assert.Same(entry, section.Selected);
    Assert.Equal("VS, Always this variant · Whole word · Exact capital letters", entry.ToString());

    section.IsCaseSensitive = false;
    Save(desk);
    Assert.False(Assert.Single(desk.Saved.WordRules).IsCaseSensitive);

    section.Remove.Execute(null);
    Save(desk);
    Assert.Empty(desk.Saved.WordRules);
    Assert.Equal((false, false, Texts.RulesEmpty), (section.HasDraft, section.HasEntries, section.EmptyText));
    Assert.False(section.Remove.CanExecute(null));
    Assert.Equal([RulePart.Row], _focus);
  });

  [Fact]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-52")]
  [Trait("Requirement", "FR-53")]
  [Trait("Requirement", "FR-84")]
  public void Add_ValidDraft_IsSavedOnlyThen() => InterfaceThread.Run(() =>
  {
    var (section, desk) = Create();

    section.New.Execute(null);
    section.Word = " Git ";
    section.Match = section.Matches[1];
    section.IsCaseSensitive = false;
    section.FinishWord();
    Save(desk);
    Assert.Equal(WordRuleSet.DefaultRules, desk.Saved.WordRules);

    section.Add.Execute(null);
    Save(desk);

    var rule = desk.Saved.WordRules[^1];
    Assert.Equal(CreateRule("Git", match: WordRuleMatch.Start, isCaseSensitive: false), rule);
    Assert.Equal((rule, "Git", false), (section.Selected?.Rule, section.Word, section.IsNew));
    Assert.Equal((Texts.RulesAdded("Git"), false), (section.Message, section.IsError));
    Assert.Equal([RulePart.Word, RulePart.Row], _focus);
  });

  [Fact]
  [Trait("Requirement", "FR-50")]
  public void Discard_NewRule_ReturnsToTheList() => InterfaceThread.Run(() =>
  {
    var (section, desk) = Create();
    section.New.Execute(null);
    section.Word = "Git";

    section.Discard.Execute(null);

    Assert.Equal(("VS", false), (section.Selected?.Title, section.IsNew));
    Assert.Equal(WordRuleSet.DefaultRules, desk.Saved.WordRules);
  });

  [Fact]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-51")]
  [Trait("Requirement", "FR-84")]
  public void Options_Changed_AreSavedAtOnce() => InterfaceThread.Run(() =>
  {
    var (section, desk) = Create(CreateRule("one", match: WordRuleMatch.AnyPart), CreateRule("two"));
    var entry = section.Selected;

    // "Always this variant" is only for a whole word.
    section.Action = section.Actions[1];
    Save(desk);
    Assert.Equal([CreateRule("one", WordRuleAction.AlwaysThisVariant), CreateRule("two")], desk.Saved.WordRules);
    Assert.Equal((false, Texts.RulesOnlyWholeWord), (section.CanChooseMatch, section.MatchHint));

    section.Action = section.Actions[0];
    section.Match = section.Matches[1];
    Save(desk);
    Assert.Equal([CreateRule("one", match: WordRuleMatch.Start), CreateRule("two")], desk.Saved.WordRules);
    Assert.Same(entry, section.Selected);
    Assert.False(section.CanDiscard);
  });

  [Fact]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-84")]
  public void Word_Changed_IsSavedWhenItIsFinished() => InterfaceThread.Run(() =>
  {
    var (section, desk) = Create(CreateRule("aaa"), CreateRule("bbb"));
    var entry = section.Selected;

    section.Word = "zzz";
    Save(desk);
    Assert.Equal((CreateRule("aaa"), true), (desk.Saved.WordRules[0], section.CanDiscard));

    section.FinishWord();
    Save(desk);
    Assert.Equal([CreateRule("zzz"), CreateRule("bbb")], desk.Saved.WordRules);
    Assert.Equal(["bbb", "zzz"], section.Entries.Select(row => row.Title));
    Assert.Same(entry, section.Selected);
  });

  /// <summary>Everything that can never match is refused with its reason, for a new and for an existing rule.</summary>
  [Theory]
  [InlineData("  ", nameof(InterfaceTexts.RulesWordEmpty))]
  [InlineData("two words", nameof(InterfaceTexts.RulesWordSpaces))]
  [InlineData("e-mail", nameof(InterfaceTexts.RulesCannotMatch))]
  [InlineData("λ", nameof(InterfaceTexts.RulesCannotMatch))]
  [InlineData("\U0001F600", nameof(InterfaceTexts.RulesCannotMatch))]
  [InlineData("12", nameof(InterfaceTexts.RulesOneLanguage), WordRuleAction.AlwaysThisVariant)]
  [InlineData("VSник", nameof(InterfaceTexts.RulesOneLanguage), WordRuleAction.AlwaysThisVariant)]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-51")]
  public void Word_CannotMatch_IsRefusedWithTheReason(
    string word, string reason, WordRuleAction action = WordRuleAction.DoNotCorrect) => InterfaceThread.Run(() =>
  {
    var expected = (string)typeof(InterfaceTexts).GetProperty(reason)!.GetValue(Texts)!;
    var (section, desk) = Create(CreateRule("one", action));

    section.Word = word;
    section.FinishWord();
    Assert.Equal(($"{expected} {Texts.RulesOldStays}", true), (section.Message, section.IsError));
    section.Discard.Execute(null);
    Assert.Equal(("one", ""), (section.Word, section.Message));

    section.New.Execute(null);
    section.Action = section.Actions.Single(choice => choice.Value == action);
    section.Word = word;
    section.Add.Execute(null);
    Assert.Equal((expected, true, true), (section.Message, section.IsError, section.IsNew));
    Save(desk);
    Assert.Equal([CreateRule("one", action)], desk.Saved.WordRules);
  });

  [Fact]
  [Trait("Requirement", "FR-50")]
  public void Word_TooLong_IsRefusedWithTheLimit() => InterfaceThread.Run(() =>
  {
    var (section, _) = Create();
    section.New.Execute(null);

    section.Word = new string('a', WordRule.MaxTextLength + 1);
    section.Add.Execute(null);

    Assert.Equal(Texts.RulesWordLong(64), section.Message);
  });

  [Fact]
  [Trait("Requirement", "FR-58")]
  public void Add_RuleInConflict_NamesTheOtherRuleAndLeadsToIt() => InterfaceThread.Run(() =>
  {
    var (section, desk) = Create(CreateRule("abc"), CreateRule("VS", WordRuleAction.AlwaysThisVariant));
    section.Search = "ab";
    section.New.Execute(null);

    // The same keys in the other layout.
    section.Word = "МЫ";
    section.Add.Execute(null);
    Save(desk);

    Assert.Equal(2, desk.Saved.WordRules.Length);
    Assert.Equal(
      $"{Texts.RulesContradiction("VS", "Always this variant")} {Texts.RulesSameKeys}", section.Message);
    Assert.Equal((true, true, Texts.RulesShowOther("VS")), (section.IsError, section.HasOther, section.ShowOtherName));

    section.ShowOther.Execute(null);
    Assert.Equal(("VS", "", false), (section.Selected?.Title, section.Search, section.HasOther));
    Assert.Equal(RulePart.Row, _focus[^1]);
  });

  [Fact]
  [Trait("Requirement", "FR-58")]
  public void Change_ToADuplicate_IsNotSaved() => InterfaceThread.Run(() =>
  {
    var (section, desk) = Create(CreateRule("aaa"), CreateRule("bbb"));

    section.Word = "bbb";
    section.FinishWord();
    Save(desk);

    Assert.Equal($"{Texts.RulesDuplicate("bbb")} {Texts.RulesOldStays}", section.Message);
    Assert.Equal([CreateRule("aaa"), CreateRule("bbb")], desk.Saved.WordRules);

    // Nobody loses a change without a word about it.
    section.Selected = section.Entries[1];
    Assert.Equal((Texts.RulesChangeLost("aaa"), "bbb"), (section.Message, section.Word));
  });

  /// <summary>Each way to another draft saves a finished word, as if the user had left the field.</summary>
  [Theory]
  [InlineData("row")]
  [InlineData("new")]
  [InlineData("offer")]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-84")]
  public void Change_ValidWordAndOtherDraft_IsSaved(string way) => InterfaceThread.Run(() =>
  {
    var (section, desk) = Create(CreateRule("aaa"), CreateRule("bbb"));

    section.Word = "ccc";
    GoOn(section, way);
    Save(desk);

    Assert.Equal([CreateRule("ccc"), CreateRule("bbb")], desk.Saved.WordRules);
    Assert.Equal((way == "new" ? null : "bbb", ""), (section.Selected?.Title, section.Message));
  });

  [Theory]
  [InlineData("row", "bbb")]
  [InlineData("new", "bbb")]
  [InlineData("offer", "bbb")]
  [InlineData("other", "bbb")]
  [InlineData("row", "two words")]
  [InlineData("new", "two words")]
  [InlineData("offer", "МЫ")]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-58")]
  public void Change_RefusedWordAndOtherDraft_TellsThatItIsNotSaved(string way, string word) => InterfaceThread.Run(() =>
  {
    WordRule[] rules = [CreateRule("aaa"), CreateRule("bbb"), CreateRule("VS", WordRuleAction.AlwaysThisVariant)];
    var (section, desk) = Create(rules);

    section.Word = word;
    section.FinishWord();
    GoOn(section, way);
    Save(desk);

    Assert.Equal(rules, desk.Saved.WordRules);
    Assert.Equal((way == "new" ? null : "bbb", way == "new"), (section.Selected?.Title, section.IsNew));
    Assert.Equal((Texts.RulesChangeLost("aaa"), true), (section.Message, section.IsError));
    Assert.Contains(RulePart.Message, _focus);
  });

  [Theory]
  [InlineData("row")]
  [InlineData("new")]
  [InlineData("offer")]
  [Trait("Requirement", "FR-50")]
  public void New_WordAndOtherDraft_TellsThatItIsNotAdded(string way) => InterfaceThread.Run(() =>
  {
    var (section, desk) = Create(CreateRule("aaa"), CreateRule("bbb"));

    section.New.Execute(null);
    section.Word = " ccc ";
    GoOn(section, way);
    Save(desk);

    Assert.Equal((Texts.RulesNewLost("ccc"), true), (section.Message, section.IsError));
    Assert.Equal(way == "new" ? "" : "bbb", section.Word);
    Assert.Equal(2, desk.Saved.WordRules.Length);

    // Without a word there is nothing to lose.
    section.New.Execute(null);
    GoOn(section, way);
    Assert.Equal("", section.Message);
  });

  /// <summary>The rule stays in the editor, although the list does not show it.</summary>
  [Fact]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-80")]
  public void Search_ChangeNotSaved_KeepsTheRuleUntilTheChangeIsUndone() => InterfaceThread.Run(() =>
  {
    var (section, _) = Create(CreateRule("aaa"), CreateRule("bbb"));
    section.Word = "bbb";
    section.FinishWord();
    var message = section.Message;

    section.Search = "bb";
    Assert.Equal(["bbb"], section.Entries.Select(entry => entry.Title));
    Assert.Equal(("aaa", "bbb", message, true), (section.Selected?.Title, section.Word, section.Message, section.IsError));

    section.Discard.Execute(null);
    Assert.Equal(("", "aaa", "aaa", ""), (section.Search, section.Selected?.Title, section.Word, section.Message));
  });

  [Fact]
  [Trait("Requirement", "FR-58")]
  public void ShowRule_RuleWithAChange_KeepsTheChange() => InterfaceThread.Run(() =>
  {
    var (section, _) = Create(CreateRule("aaa"), CreateRule("bbb"));
    section.Word = "bbb";

    section.ShowRule(CreateRule("aaa"));

    Assert.Equal(("aaa", "bbb", true), (section.Selected?.Title, section.Word, section.CanDiscard));
  });

  [Fact]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-84")]
  public void Finish_RefusedWord_TellsItOnce() => InterfaceThread.Run(() =>
  {
    var (section, _) = Create(CreateRule("aaa"), CreateRule("bbb"));
    Assert.Equal((true, ""), (section.Finish(), section.Unsaved));

    section.Word = "bbb";
    Assert.False(section.Finish());
    Assert.True(section.Finish());
    Assert.Equal($"{Texts.RulesChangeLost("aaa")} {Texts.RulesFinishLater}", section.Unsaved);

    // Another word is another change.
    section.Word = "two words";
    Assert.False(section.Finish());

    section.Word = "ccc";
    Assert.Equal((true, ""), (section.Finish(), section.Unsaved));
  });

  /// <summary>A settings file that was changed by hand. The program uses only the earlier rule.</summary>
  [Fact]
  [Trait("Requirement", "FR-58")]
  public void Entries_FileWithConflicts_TellWhichRuleIsNotUsed() => InterfaceThread.Run(() =>
  {
    var vs = CreateRule("VS", WordRuleAction.AlwaysThisVariant);
    var (section, desk) = Create(vs, vs, CreateRule("МЫ"));

    Assert.Equal([false, true, true], section.Entries.Select(entry => entry.Winner is not null));
    section.Selected = section.Entries[2];
    Assert.StartsWith(Texts.RulesNotUsed, section.Selected!.Summary, StringComparison.Ordinal);
    Assert.Equal((Texts.RulesNotUsedHint("VS"), true), (section.Message, section.HasOther));

    section.Selected = section.Entries[1];
    section.Remove.Execute(null);
    section.Selected = section.Entries[0];
    section.Remove.Execute(null);
    Save(desk);
    Assert.Null(Assert.Single(section.Entries).Winner);
  });

  [Fact]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-80")]
  public void Remove_MiddleOfTheList_SelectsTheNextRow() => InterfaceThread.Run(() =>
  {
    var (section, desk) = Create(CreateRule("c"), CreateRule("a"), CreateRule("b"));
    Assert.Equal(["a", "b", "c"], section.Entries.Select(entry => entry.Title));

    section.Selected = section.Entries[1];
    section.Remove.Execute(null);
    Assert.Equal("c", section.Selected.Title);
    section.Remove.Execute(null);
    Assert.Equal("a", section.Selected.Title);
    Save(desk);

    Assert.Equal([CreateRule("a")], desk.Saved.WordRules);
    Assert.Equal([RulePart.Row, RulePart.Row], _focus);
  });

  [Fact]
  [Trait("Requirement", "FR-80")]
  public void Search_PartOfAWord_ShowsOnlyTheseRules() => InterfaceThread.Run(() =>
  {
    var (section, _) = Create(CreateRule("GitHub"), CreateRule("Visual"), CreateRule("привет"));

    section.Search = " HUB";
    Assert.Equal(["GitHub"], section.Entries.Select(entry => entry.Title));

    section.Search = "nothing";
    Assert.Equal((null, Texts.RulesNothingFound, true), (section.Selected, section.EmptyText, section.HasRules));

    section.Search = "";
    Assert.Equal((3, true), (section.Entries.Count, section.Selected is not null));
  });

  [Fact]
  [Trait("Requirement", "FR-81")]
  public void Refresh_OtherLanguage_ChangesTheTextsAndTheMessage() => InterfaceThread.Run(() =>
  {
    var (section, desk) = Create();
    section.Word = "";
    section.FinishWord();

    desk.Changes.Apply(settings => settings with { InterfaceLanguage = InterfaceLanguage.Russian });
    section.Refresh();

    var russian = InterfaceTexts.For(InterfaceLanguage.Russian);
    Assert.Equal("Правила", section.Name);
    Assert.Equal($"{russian.RulesWordEmpty} {russian.RulesOldStays}", section.Message);
    Assert.Equal("Всегда этот вариант", section.Actions[1].Name);
    Assert.StartsWith("Всегда этот вариант", section.Entries[0].Summary, StringComparison.Ordinal);
  });

  [Fact]
  [Trait("Requirement", "FR-58")]
  public void ShowRule_UnknownRule_ChangesNothing() => InterfaceThread.Run(() =>
  {
    var (section, _) = Create();

    section.ShowRule(CreateRule("other"));

    Assert.Equal("VS", section.Selected?.Title);
  });

  internal static WordRule CreateRule(
    string text,
    WordRuleAction action = WordRuleAction.DoNotCorrect,
    WordRuleMatch match = WordRuleMatch.WholeWord,
    bool isCaseSensitive = true)
  {
    Assert.True(WordRule.TryCreate(text, action, out var rule, out _, match, isCaseSensitive));
    return rule;
  }

  /// <summary>Leaves the draft: to the rule "bbb", or to a new one.</summary>
  private static void GoOn(RulesSection section, string way)
  {
    switch (way)
    {
      case "row":
        section.Selected = section.Entries.Single(entry => entry.Title == "bbb");
        break;
      case "new":
        section.New.Execute(null);
        break;
      case "other":
        section.ShowOther.Execute(null);
        break;
      default:
        section.ShowRule(CreateRule("bbb"));
        break;
    }
  }

  private static void Save(SettingsDesk desk) => ViewPicture.WaitFor(desk.Changes.LastChange);

  private (RulesSection Section, SettingsDesk Desk) Create(params WordRule[] rules)
  {
    var desk = new SettingsDesk(rules: rules is [] ? null : rules);
    var section = new RulesSection(desk.Changes) { FocusWanted = _focus.Add };
    desk.Changes.Changed += (_, _) => section.Refresh();
    return (section, desk);
  }
}
