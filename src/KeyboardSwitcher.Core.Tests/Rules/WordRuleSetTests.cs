using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Tests.Layouts;

namespace KeyboardSwitcher.Core.Tests.Rules;

public class WordRuleSetTests
{
  private const WordRuleOutcome NoRule = WordRuleOutcome.NoRule;
  private const WordRuleOutcome KeepText = WordRuleOutcome.KeepText;

  private static readonly WordRuleSituation InsideWord = new(WordMoment.InsideWord);

  [Fact]
  [Trait("Requirement", "FR-59")]
  public void DefaultRules_NewInstallation_HaveTheVariantVs()
  {
    var rule = Assert.Single(WordRuleSet.DefaultRules);

    Assert.Equal(Always("VS"), rule);
    Assert.True(rule.IsCaseSensitive);
  }

  [Theory]
  [InlineData("МЫ", "VS")]
  [InlineData("VS", null)]
  [InlineData("мы", null)]
  [InlineData("Мы", null)]
  [Trait("Requirement", "FR-52")]
  [Trait("Requirement", "FR-53")]
  [Trait("Requirement", "FR-59")]
  public void Decide_DefaultRules_ChangeOnlyTheWordInCapitals(string typed, string? replacement)
  {
    var set = CreateSet([.. WordRuleSet.DefaultRules]);

    var decision = Decide(set, typed);

    Assert.Equal(replacement, Replace(decision, typed));
    Assert.Equal(replacement is null ? null : Language.English, decision.Language);
  }

  [Fact]
  [Trait("Requirement", "FR-53")]
  public void Decide_DoNotCorrect_IsComparedOnlyWithTheTypedText()
  {
    var set = CreateSet(Keep("МЫ"));

    Assert.Equal(KeepText, Decide(set, "МЫ").Outcome);
    Assert.Equal(NoRule, Decide(set, "VS").Outcome);
  }

  [Theory]
  [InlineData("VS", "МЫ", Language.English)]
  [InlineData("мышь", "vsim", Language.Russian)]
  [InlineData("C++", "С++", Language.English)]
  [Trait("Requirement", "FR-53")]
  [Trait("Requirement", "FR-56")]
  public void Decide_Variant_IsComparedWithBothReadings(string variant, string wrong, Language language)
  {
    var set = CreateSet(Always(variant));

    Assert.Equal(KeepText, Decide(set, variant).Outcome);
    var decision = Decide(set, wrong);
    Assert.Equal(variant, Replace(decision, wrong));
    Assert.Equal(language, decision.Language);
  }

  [Theory]
  [InlineData("МЫ")]
  [InlineData("мы")]
  [InlineData("Мы")]
  [InlineData("vs")]
  [InlineData("vS")]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-52")]
  public void Decide_VariantInAnyLetterCase_GivesTheLetterCaseOfTheRule(string typed)
  {
    var set = CreateSet(Always("Vs", isCaseSensitive: false));

    var decision = Decide(set, typed);

    Assert.Equal("Vs", Replace(decision, typed));
    Assert.Equal(Language.English, decision.Language);
    Assert.Equal(KeepText, Decide(set, "Vs").Outcome);
  }

  [Fact]
  [Trait("Requirement", "FR-52")]
  public void Decide_DoNotCorrect_FollowsTheCaseSensitivity()
  {
    Assert.Equal(NoRule, Decide(CreateSet(Keep("DBase")), "dbase").Outcome);
    Assert.Equal(KeepText, Decide(CreateSet(Keep("DBase", isCaseSensitive: false)), "dbASE").Outcome);
    Assert.Equal(KeepText, Decide(CreateSet(Keep("Мы", isCaseSensitive: false)), "мЫ").Outcome);
  }

  [Theory]
  [InlineData(true, false)]
  [InlineData(false, true)]
  [Trait("Requirement", "FR-57")]
  public void Decide_VariantAmongCapitals_DoesNotReplace(bool isCapsLockOn, bool isAfterCapitals)
  {
    var situation = new WordRuleSituation(IsCapsLockOn: isCapsLockOn, IsAfterCapitals: isAfterCapitals);
    var set = CreateSet(Always("VS", isCaseSensitive: false));

    Assert.Equal(NoRule, Decide(set, "МЫ", situation).Outcome);
    Assert.Equal(KeepText, Decide(set, "VS", situation).Outcome);
    Assert.Equal(KeepText, Decide(set, "vs", situation).Outcome);
  }

  [Fact]
  [Trait("Requirement", "FR-57")]
  [Trait("Requirement", "FR-58")]
  public void Decide_VariantAmongCapitals_LeavesTheWordToALessExactRule()
  {
    var set = CreateSet(Always("VS"), Keep("М", WordRuleMatch.Start));

    Assert.Equal("VS", Replace(Decide(set, "МЫ"), "МЫ"));
    Assert.Equal(KeepText, Decide(set, "МЫ", new WordRuleSituation(IsCapsLockOn: true)).Outcome);
  }

  [Theory]
  [InlineData("МЫ", NoRule)]
  [InlineData("МЫШЬ", NoRule)]
  [InlineData("VS", KeepText)]
  [Trait("Requirement", "FR-56")]
  public void Decide_VariantInsideWord_NeverReplaces(string typed, WordRuleOutcome expected) =>
    Assert.Equal(expected, Decide(CreateSet(Always("VS")), typed, InsideWord).Outcome);

  [Theory]
  [InlineData("МЫШЬ")]
  [InlineData("VSCode")]
  [InlineData("VS2")]
  [Trait("Requirement", "FR-56")]
  public void Decide_LongerWord_HasNoVariant(string typed) =>
    Assert.Equal(NoRule, Decide(CreateSet(Always("VS")), typed).Outcome);

  [Theory]
  [InlineData("VS", "МЫб", "VS,")]
  [InlineData("VS", "хМЫъ", "[VS]")]
  [InlineData("VS", "ЭМЫЭ", "\"VS\"")]
  [InlineData("VS", "ёМЫё", "`VS`")]
  [InlineData("VS", "БМЫЮ", "<VS>")]
  [InlineData(".NET", "ЮТУЕ", null)]
  [InlineData(".NET", "юТУЕ", ".NET")]
  [InlineData(".NET", "юТУЕб", ".NET,")]
  [InlineData("NET", "юТУЕ", ".NET")]
  [InlineData("C++", "С++б", "C++,")]
  [InlineData("C", "С++", null)]
  [InlineData("люблю", "k.,k.", "люблю")]
  [Trait("Requirement", "FR-16")]
  public void Decide_MarksAroundAVariant_AreKept(string variant, string typed, string? replacement) =>
    Assert.Equal(replacement, Replace(Decide(CreateSet(Always(variant)), typed), typed));

  [Fact]
  [Trait("Requirement", "FR-16")]
  public void Decide_WrongLetterCaseBetweenMarks_TakesTheMarksFromTheTypedText()
  {
    var set = CreateSet(Always("VS", isCaseSensitive: false));

    Assert.Equal("[VS],", Replace(Decide(set, "[vs],"), "[vs],"));
  }

  [Theory]
  [InlineData("DBase", WordRuleMatch.WholeWord, "\"DBase\"", KeepText)]
  [InlineData("DBase", WordRuleMatch.WholeWord, "DBase,", KeepText)]
  [InlineData("DBase", WordRuleMatch.WholeWord, "DBases", NoRule)]
  [InlineData("DBase", WordRuleMatch.WholeWord, "\0DBase", NoRule)]
  [InlineData("C", WordRuleMatch.WholeWord, "C++", NoRule)]
  [InlineData("DB", WordRuleMatch.Start, "[DBase", KeepText)]
  [InlineData("DB", WordRuleMatch.Start, "MyDB", NoRule)]
  [InlineData("DB", WordRuleMatch.AnyPart, "MyDBase", KeepText)]
  [InlineData("DB", WordRuleMatch.AnyPart, "Base", NoRule)]
  [Trait("Requirement", "FR-16")]
  [Trait("Requirement", "FR-51")]
  public void Decide_DoNotCorrect_FollowsTheMatchType(string text, WordRuleMatch match, string typed, WordRuleOutcome expected) =>
    Assert.Equal(expected, Decide(CreateSet(Keep(text, match)), typed).Outcome);

  [Theory]
  [InlineData("DBase", WordRuleMatch.WholeWord, "DBas", KeepText)]
  [InlineData("DBase", WordRuleMatch.WholeWord, "\"DBas", KeepText)]
  [InlineData("DBase", WordRuleMatch.WholeWord, "DBase", KeepText)]
  [InlineData("DBase", WordRuleMatch.WholeWord, "DBase,", KeepText)]
  [InlineData("DBase", WordRuleMatch.WholeWord, "DBases", NoRule)]
  [InlineData("DBase", WordRuleMatch.WholeWord, "MyDBas", NoRule)]
  [InlineData("DBase", WordRuleMatch.Start, "DBas", KeepText)]
  [InlineData("DBase", WordRuleMatch.Start, "DBases", KeepText)]
  [InlineData("DBase", WordRuleMatch.Start, "MyDBas", NoRule)]
  [InlineData("DBase", WordRuleMatch.AnyPart, "MyDBas", KeepText)]
  [InlineData("DBase", WordRuleMatch.AnyPart, "MyDBases", KeepText)]
  [InlineData("DBase", WordRuleMatch.AnyPart, "MyDBx", NoRule)]
  [InlineData(".NET", WordRuleMatch.WholeWord, ".NE", KeepText)]
  [Trait("Requirement", "FR-10")]
  [Trait("Requirement", "FR-50")]
  public void Decide_UnfinishedWord_IsProtectedWhileARuleCanStillMatch(
    string text,
    WordRuleMatch match,
    string typed,
    WordRuleOutcome expected) =>
    Assert.Equal(expected, Decide(CreateSet(Keep(text, match)), typed, InsideWord).Outcome);

  [Fact]
  [Trait("Requirement", "FR-10")]
  [Trait("Requirement", "FR-53")]
  public void Decide_UnfinishedVariantInTheRightLayout_IsProtected()
  {
    var set = CreateSet(Always("DBase"));

    Assert.Equal(KeepText, Decide(set, "DBas", InsideWord).Outcome);
    Assert.Equal(NoRule, Decide(set, "DBas").Outcome);
  }

  [Fact]
  [Trait("Requirement", "FR-58")]
  public void Decide_SeveralRules_TheMatchTypeDecidesInAnyOrder()
  {
    WordRule[] rules = [Keep("Ы", WordRuleMatch.AnyPart), Keep("МЫ", WordRuleMatch.Start), Always("VS")];

    foreach (var set in new[] { CreateSet(rules), CreateSet([.. rules.Reverse()]) })
    {
      Assert.Equal("VS", Replace(Decide(set, "МЫ"), "МЫ"));
      Assert.Equal(KeepText, Decide(set, "МЫШЬ").Outcome);
    }
  }

  [Fact]
  [Trait("Requirement", "FR-16")]
  [Trait("Requirement", "FR-58")]
  public void Decide_TwoWholeWordRules_TheOneWithFewerMarksOutsideWins()
  {
    var set = CreateSet(Keep("he"), Always("руб"));

    Assert.Equal("руб", Replace(Decide(set, "he,"), "he,"));
    Assert.Equal(KeepText, Decide(set, "he.").Outcome);
  }

  [Fact]
  [Trait("Requirement", "AL-4")]
  public void Decide_TypedKeyWithoutACharacter_IsNotReplaced()
  {
    var set = CreateSet(Always("VS"));

    Assert.Equal(NoRule, set.Decide("М\0", "VS", default).Outcome);
    Assert.Equal(NoRule, set.Decide("МЫ\0", "VS,", default).Outcome);
  }

  [Fact]
  [Trait("Requirement", "FR-58")]
  public void Decide_EmptySetOrEmptyWord_HasNoRule()
  {
    Assert.Equal(NoRule, Decide(CreateSet(), "МЫ").Outcome);
    Assert.Equal(NoRule, Decide(CreateSet(Always("VS")), "").Outcome);
    Assert.Equal(NoRule, Decide(CreateSet(Always("VS")), "", InsideWord).Outcome);
  }

  // In the last case only the capital "Б" gives the mark "<", so the letter case matters before the conversion.
  [Theory]
  [InlineData("VS", true, "VS", true)]
  [InlineData("VS", true, "vs", false)]
  [InlineData("VS", false, "vs", true)]
  [InlineData("VS", true, "МЫ", true)]
  [InlineData("VS", false, "мы", true)]
  [InlineData("VS", true, "мы", false)]
  [InlineData(".NET", true, "юТУЕ", true)]
  [InlineData("<b", true, "би", false)]
  [Trait("Requirement", "FR-58")]
  public void TryCreate_VariantAndDoNotCorrectForTheSameWord_Contradict(
    string variant,
    bool isVariantCaseSensitive,
    string kept,
    bool isKeptCaseSensitive) =>
    AssertConflict(
      WordRuleConflictKind.Contradiction,
      Always(variant, isVariantCaseSensitive),
      Keep(kept, isCaseSensitive: isKeptCaseSensitive));

  [Theory]
  [InlineData("VS", true, "МЫ", true)]
  [InlineData("VS", false, "мы", true)]
  [InlineData("VS", true, "Vs", false)]
  [InlineData("VS", false, "vs", false)]
  [Trait("Requirement", "FR-58")]
  public void TryCreate_TwoVariantsForTheSameKeys_Contradict(
    string first,
    bool isFirstCaseSensitive,
    string second,
    bool isSecondCaseSensitive) =>
    AssertConflict(
      WordRuleConflictKind.Contradiction,
      Always(first, isFirstCaseSensitive),
      Always(second, isSecondCaseSensitive));

  [Fact]
  [Trait("Requirement", "FR-58")]
  public void TryCreate_RulesWithTheSameEffect_AreDuplicates()
  {
    AssertConflict(WordRuleConflictKind.Duplicate, Always("VS"), Always("VS"));
    AssertConflict(WordRuleConflictKind.Duplicate, Always("VS"), Always("VS", isCaseSensitive: false));
    AssertConflict(WordRuleConflictKind.Duplicate, Keep("DBase"), Keep("DBase"));
    AssertConflict(WordRuleConflictKind.Duplicate, Keep("dbase"), Keep("DBase", isCaseSensitive: false));
    AssertConflict(WordRuleConflictKind.Duplicate, Keep("DB", WordRuleMatch.Start), Keep("DB", WordRuleMatch.Start));
  }

  [Fact]
  [Trait("Requirement", "FR-52")]
  [Trait("Requirement", "FR-58")]
  public void TryCreate_RulesForDifferentWords_AreAccepted()
  {
    WordRule[] rules =
    [
      Always("VS"),
      Always("vs"),
      Keep("Мы"),
      Keep("Vs"),
      Keep("VS", WordRuleMatch.Start),
      Keep("VS", WordRuleMatch.AnyPart),
      Keep("МЫ", WordRuleMatch.Start),
      Keep("ghbdtn"),
      Keep("привет"),
    ];

    var set = CreateSet(rules);

    Assert.Equal(rules, set.Rules);
  }

  [Fact]
  [Trait("Requirement", "FR-58")]
  public void TryCreate_ConflictAfterOtherRules_GivesBothPositions()
  {
    Assert.False(WordRuleSet.TryCreate(
      [Keep("DBase"), Always("VS"), Keep("Мы"), Keep("МЫ")], StandardLayouts.Both, out var set, out var conflict));

    Assert.Null(set);
    Assert.Equal(new WordRuleConflict(WordRuleConflictKind.Contradiction, 1, 3), conflict);
  }

  [Fact]
  [Trait("Requirement", "FR-58")]
  public void CreateFromCompatible_ConflictingRules_KeepsTheEarlierOnesAndReportsTheRest()
  {
    WordRule[] rules = [Keep("one"), Always("VS"), Keep("МЫ"), Keep("one"), Keep("two")];

    var set = WordRuleSet.CreateFromCompatible(rules, StandardLayouts.Both, out var conflicts);

    Assert.Equal([rules[0], rules[1], rules[4]], set.Rules);
    Assert.Equal(
      [
        new WordRuleConflict(WordRuleConflictKind.Contradiction, 1, 2),
        new WordRuleConflict(WordRuleConflictKind.Duplicate, 0, 3),
      ],
      conflicts);
  }

  [Fact]
  [Trait("Requirement", "FR-58")]
  public void FindConflict_NewRule_NamesTheRuleInTheWay()
  {
    WordRule[] rules = [Keep("one"), Always("VS")];

    Assert.Equal(WordRuleConflictKind.Contradiction, Find(Keep("МЫ"), StandardLayouts.Both, out var other));
    Assert.Same(rules[1], other);
    Assert.Equal(WordRuleConflictKind.Duplicate, Find(Keep("ONE", isCaseSensitive: false), StandardLayouts.Both, out other));
    Assert.Same(rules[0], other);
    Assert.Null(Find(Keep("two"), StandardLayouts.Both, out other));
    Assert.Null(other);

    // Without layouts nobody knows the keys, but the same text is still the same.
    Assert.Null(Find(Keep("МЫ"), null, out _));
    Assert.Equal(WordRuleConflictKind.Contradiction, Find(Keep("VS"), null, out _));

    WordRuleConflictKind? Find(WordRule rule, WorkingLayouts? layouts, out WordRule? found) =>
      WordRuleSet.FindConflict(rule, rules, layouts, out found);
  }

  [Fact]
  [Trait("Requirement", "FR-16")]
  public void WriteReplacement_DecisionWithoutReplacement_Throws() =>
    Assert.Throws<InvalidOperationException>(() => default(WordRuleDecision).WriteReplacement("МЫ", "VS", new char[2]));

  [Fact]
  [Trait("Requirement", "SEC-2")]
  public void Decide_ReadingsOfDifferentLengths_ThrowsWithoutTheText()
  {
    var exception = Assert.Throws<ArgumentException>(() => CreateSet().Decide("secret", "ыусшуе1", default));

    Assert.DoesNotContain("secret", exception.ToString(), StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain("ыусшуе", exception.ToString(), StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  [Trait("Requirement", "SEC-2")]
  public void ToString_Decision_HidesTheText()
  {
    var decision = Decide(CreateSet(Always("VS")), "МЫ");

    Assert.Equal(nameof(WordRuleDecision), decision.ToString());
  }

  [Fact]
  [Trait("Requirement", "NFR-1")]
  public void Decide_HundredsOfRules_AllocatesNothing()
  {
    var set = CreateSet(
    [
      Always("VS"),
      .. Enumerable.Range(0, 100).Select(i => Keep($"Word{i}", isCaseSensitive: false)),
      .. Enumerable.Range(0, 100).Select(i => Keep($"Start{i}", WordRuleMatch.Start)),
      .. Enumerable.Range(0, 100).Select(i => Keep($"Part{i}", WordRuleMatch.AnyPart, isCaseSensitive: false)),
    ]);
    var destination = new char[8];
    Allocations.AssertNone(DecideAll);

    void DecideAll()
    {
      set.Decide("МЫб", "VS,", default).WriteReplacement("МЫб", "VS,", destination);
      set.Decide("ghbdtn", "привет", default);
      set.Decide("ghbdtn", "привет", InsideWord);
    }
  }

  private static WordRule Always(string text, bool isCaseSensitive = true) =>
    Create(text, WordRuleAction.AlwaysThisVariant, WordRuleMatch.WholeWord, isCaseSensitive);

  private static WordRule Keep(
    string text,
    WordRuleMatch match = WordRuleMatch.WholeWord,
    bool isCaseSensitive = true) =>
    Create(text, WordRuleAction.DoNotCorrect, match, isCaseSensitive);

  private static WordRule Create(string text, WordRuleAction action, WordRuleMatch match, bool isCaseSensitive)
  {
    Assert.True(WordRule.TryCreate(text, action, out var rule, out _, match, isCaseSensitive));
    return rule;
  }

  private static WordRuleSet CreateSet(params WordRule[] rules)
  {
    Assert.True(WordRuleSet.TryCreate(rules, StandardLayouts.Both, out var set, out _));
    return set;
  }

  private static void AssertConflict(WordRuleConflictKind kind, WordRule first, WordRule second)
  {
    foreach (var rules in new WordRule[][] { [first, second], [second, first] })
    {
      Assert.False(WordRuleSet.TryCreate(rules, StandardLayouts.Both, out _, out var conflict));
      Assert.Equal(new WordRuleConflict(kind, 0, 1), conflict);
    }
  }

  private static WordRuleDecision Decide(WordRuleSet set, string typed, WordRuleSituation situation = default) =>
    set.Decide(typed, ReadOther(typed), situation);

  /// <summary>Returns the new text, or null if the decision is not a replacement.</summary>
  private static string? Replace(WordRuleDecision decision, string typed)
  {
    if (decision.Outcome != WordRuleOutcome.Replace)
    {
      return null;
    }

    var destination = new char[typed.Length];
    decision.WriteReplacement(typed, ReadOther(typed), destination);
    return new string(destination);
  }

  private static string ReadOther(string typed)
  {
    var active = typed.Any(character => character is (>= 'А' and <= 'я') or 'ё' or 'Ё')
      ? Language.Russian
      : Language.English;
    return StandardLayouts.Both.Convert(typed, active).Text;
  }
}
