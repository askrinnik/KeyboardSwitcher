using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Tests.Detection;
using KeyboardSwitcher.Core.Tests.Layouts;

namespace KeyboardSwitcher.Core.Tests.Correction;

public class WordCorrectorTests
{
  private const SkipReason NotNeeded = SkipReason.NotNeeded;
  private const SkipReason LowConfidence = SkipReason.LowConfidence;
  private const SkipReason Protected = SkipReason.ProtectedText;

  private static readonly WordCorrector Corrector = new(new LanguageDetector(
    TestLanguageModel.Create(
      Language.Russian,
      new Dictionary<string, double>
      {
        ["привет"] = 12,
        ["это"] = 16.5,
        ["что"] = 17,
        ["или"] = 14.5,
        ["мы"] = 15,
        ["ты"] = 15,
        ["тема"] = 11,
        ["меч"] = 10,
        ["мышь"] = 10,
        ["руку"] = 11,
        ["мгц"] = 4.8,
        ["люблю"] = 13,
      },
      terms: ["сервер"],
      unknown: ["краминор"]),
    TestLanguageModel.Create(
      Language.English,
      new Dictionary<string, double>
      {
        ["hello"] = 12,
        ["here"] = 14,
        ["the"] = 17,
        ["camel"] = 9,
        ["case"] = 12,
        ["dbase"] = 5,
      },
      terms: ["vs", "api", "oauth", "ios"],
      unknown: ["gjl", "ienumerable"])));

  private static readonly WordRuleSet NoRules = CreateRules();

  private static readonly PhraseContext Russian = new(Language.Russian);
  private static readonly PhraseContext RussianCapitals = new(Language.Russian, IsInCapitals: true);

  [Theory]
  [InlineData("ghbdtn", "привет", Language.Russian)]
  [InlineData("Ghbdtn", "Привет", Language.Russian)]
  [InlineData("GHBDTN", "ПРИВЕТ", Language.Russian)]
  [InlineData("k.,k.", "люблю", Language.Russian)]
  [InlineData("руддщ", "hello", Language.English)]
  [InlineData("Руддщ", "Hello", Language.English)]
  [Trait("Requirement", "FR-11")]
  [Trait("Requirement", "FR-12")]
  [Trait("Requirement", "FR-16")]
  public void Decide_WordInTheWrongLayout_GivesTheOtherReadingAndItsLanguage(string typed, string expected, Language language)
  {
    var decision = AssertCorrected(expected, typed, CorrectionReason.Algorithm);

    Assert.Equal(language, decision.Language);
    Assert.False(decision.MustTurnCapsLockOff);
  }

  [Theory]
  [InlineData("привет")]
  [InlineData("hello")]
  [InlineData("2024")]
  [InlineData("")]
  [Trait("Requirement", "AL-4")]
  public void Decide_CorrectText_NeedsNoCorrection(string typed) => AssertSkipped(NotNeeded, typed);

  [Fact]
  [Trait("Requirement", "AL-4")]
  public void Decide_SmallMargin_KeepsTheText() => AssertSkipped(LowConfidence, "руку");

  [Fact]
  [Trait("Requirement", "AL-4")]
  public void Decide_InputLongerThanAWord_KeepsTheText()
  {
    AssertSkipped(LowConfidence, new string('g', 65));
    AssertSkipped(NotNeeded, new string('.', 64));
  }

  [Fact]
  [Trait("Requirement", "AL-4")]
  public void Decide_KeyWithoutACharacter_KeepsTheText()
  {
    KeyStroke[] keys = [.. TypedKeys.Of("ghbdtn"), default];
    var destination = new char[keys.Length];

    var decision = Corrector.Decide(keys, StandardLayouts.Both, NoRules, new(Language.English), destination);

    Assert.False(decision.IsCorrection);
    Assert.All(destination, character => Assert.Equal('\0', character));
  }

  [Fact]
  [Trait("Requirement", "FR-10")]
  [Trait("Requirement", "AL-5")]
  public void Decide_InsideAWord_CorrectsOnlyWithHighConfidence()
  {
    AssertCorrected("прив", "ghbd", CorrectionReason.Algorithm, Inside("ghbd"));
    AssertSkipped(LowConfidence, "ghb", Inside("ghb"));

    // The margin of 6 is enough only at the end of the word.
    var afterEnglish = Situation("руку") with { Phrase = new(Language.English) };
    AssertCorrected("here", "руку", CorrectionReason.Algorithm, afterEnglish);
    AssertSkipped(LowConfidence, "руку", afterEnglish with { Moment = WordMoment.InsideWord });
  }

  [Fact]
  [Trait("Requirement", "FR-10")]
  [Trait("Requirement", "FR-17")]
  public void Decide_ProtectedShapeInsideAWord_WaitsForTheEnd()
  {
    var insideName = Inside("ntvf") with { Surroundings = new('_') };

    AssertSkipped(Protected, "ntvf", insideName);
    AssertCorrected("тема", "ntvf", CorrectionReason.Algorithm, insideName with { Moment = WordMoment.EndOfWord });
    AssertSkipped(Protected, "GHBD", Inside("GHBD"));
  }

  [Fact]
  [Trait("Requirement", "FR-10")]
  [Trait("Requirement", "FR-20")]
  public void Decide_LetterCaseInsideAWord_IsNotCorrected()
  {
    AssertSkipped(NotNeeded, "ПРиве", Inside("ПРиве"));
    AssertCorrected("пРИВ", "gHBD", CorrectionReason.Algorithm, Inside("gHBD"), isCapsLockOn: true);
  }

  [Theory]
  [InlineData(ApplicationMode.Normal, true, true)]
  [InlineData(ApplicationMode.Careful, false, true)]
  [InlineData(ApplicationMode.ManualOnly, false, false)]
  [InlineData(ApplicationMode.Off, false, false)]
  [Trait("Requirement", "FR-40")]
  public void Decide_Mode_AllowsTheMomentsOfTheTable(ApplicationMode mode, bool isInsideAllowed, bool isEndAllowed)
  {
    Check(isInsideAllowed, Inside("ghbdtn") with { Mode = mode });
    Check(isEndAllowed, Situation("ghbdtn") with { Mode = mode });

    static void Check(bool isAllowed, CorrectionSituation situation)
    {
      if (isAllowed)
      {
        AssertCorrected("привет", "ghbdtn", CorrectionReason.Algorithm, situation);
      }
      else
      {
        AssertSkipped(SkipReason.Mode, "ghbdtn", situation);
      }
    }
  }

  [Fact]
  [Trait("Requirement", "FR-40")]
  [Trait("Requirement", "AL-5")]
  public void Decide_CarefulMode_NeedsAHigherMargin()
  {
    var situation = Situation("руку") with { Phrase = new(Language.English) };

    AssertCorrected("here", "руку", CorrectionReason.Algorithm, situation);
    AssertSkipped(LowConfidence, "руку", situation with { Mode = ApplicationMode.Careful });
  }

  [Theory]
  [InlineData(ApplicationMode.Normal, true)]
  [InlineData(ApplicationMode.Careful, true)]
  [InlineData(ApplicationMode.ManualOnly, false)]
  [InlineData(ApplicationMode.Off, false)]
  [Trait("Requirement", "FR-40")]
  [Trait("Requirement", "FR-56")]
  public void Decide_VariantRule_WorksInTheNormalAndTheCarefulMode(ApplicationMode mode, bool isReplaced)
  {
    var rules = CreateRules(Always("VS"));
    var situation = Situation("МЫ") with { Mode = mode };

    if (isReplaced)
    {
      AssertCorrected("VS", "МЫ", CorrectionReason.Rule, situation, rules);
    }
    else
    {
      AssertSkipped(SkipReason.Mode, "МЫ", situation, rules);
    }
  }

  // Acceptance criterion 11 of the PRD.
  [Theory]
  [InlineData("МЫ", "VS")]
  [InlineData("VS", null)]
  [InlineData("мы", null)]
  [InlineData("Мы", null)]
  [InlineData("МЫШЬ", null)]
  [Trait("Requirement", "FR-52")]
  [Trait("Requirement", "FR-56")]
  [Trait("Requirement", "FR-59")]
  public void Decide_DefaultRule_ReplacesOnlyTheWordInCapitals(string typed, string? expected)
  {
    var rules = CreateRules([.. WordRuleSet.DefaultRules]);

    if (expected is null)
    {
      Assert.False(Decide(typed, Situation(typed), rules).Decision.IsCorrection);
    }
    else
    {
      Assert.Equal(Language.English, AssertCorrected(expected, typed, CorrectionReason.Rule, rules: rules).Language);
    }
  }

  [Fact]
  [Trait("Requirement", "FR-57")]
  [Trait("Requirement", "FR-58")]
  public void Decide_VariantAfterCapitalsInTheSameLanguage_LeavesTheRussianText()
  {
    var rules = CreateRules([.. WordRuleSet.DefaultRules]);
    var first = Decide("ЭТО", Situation("ЭТО"), rules).Decision;

    // The rule is blocked, so the algorithm decides, and it must not give "VS" either.
    Assert.Equal(RussianCapitals, first.Phrase);
    AssertSkipped(NotNeeded, "МЫ", Situation("МЫ") with { Phrase = first.Phrase }, rules);
    AssertSkipped(NotNeeded, "МЫ", Situation("МЫ") with { IsCapsLockOn = true }, rules);

    AssertCorrected("VS", "МЫ", CorrectionReason.Rule, Situation("МЫ") with { Phrase = Russian }, rules);
    var afterEnglishCapitals = new PhraseContext(Language.English, IsInCapitals: true);
    AssertCorrected("VS", "МЫ", CorrectionReason.Rule, Situation("МЫ") with { Phrase = afterEnglishCapitals }, rules);
  }

  // Acceptance criterion 12 of the PRD.
  [Fact]
  [Trait("Requirement", "FR-22")]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-58")]
  public void Decide_DoNotCorrectRule_KeepsTheTwoCapitals()
  {
    AssertCorrected("Привет", "ПРивет", CorrectionReason.LetterCase);
    AssertSkipped(SkipReason.Rule, "ПРивет", rules: CreateRules(Keep("ПРивет")));
    AssertCorrected("Dbase", "DBase", CorrectionReason.LetterCase);
    AssertSkipped(SkipReason.Rule, "DBase", rules: CreateRules(Keep("DBase")));
  }

  [Fact]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-58")]
  public void Decide_DoNotCorrectRule_WinsOverTheAlgorithm()
  {
    var rules = CreateRules(Keep("ghbdtn"));

    AssertSkipped(SkipReason.Rule, "ghbdtn", rules: rules);
    AssertSkipped(SkipReason.Rule, "ghbd", Inside("ghbd"), rules);
    AssertCorrected("Привет", "Ghbdtn", CorrectionReason.Algorithm, rules: rules);
  }

  [Theory]
  [InlineData("пРИВЕТ", "Привет", CorrectionReason.LetterCase, Language.Russian)]
  [InlineData("hELLO", "Hello", CorrectionReason.LetterCase, Language.English)]
  [InlineData("gHBDTN", "Привет", CorrectionReason.Algorithm, Language.Russian)]
  [InlineData("рУДДЩ", "Hello", CorrectionReason.Algorithm, Language.English)]
  [InlineData("сЕРВЕР", "Сервер", CorrectionReason.LetterCase, Language.Russian)]
  [Trait("Requirement", "FR-20")]
  public void Decide_AccidentalCapsLock_CorrectsTheWordInOneStep(
    string typed, string expected, CorrectionReason reason, Language language)
  {
    var capsLockOn = Situation(typed) with { IsCapsLockOn = true };

    var decision = AssertCorrected(expected, typed, reason, capsLockOn, isCapsLockOn: true);

    Assert.Equal(language, decision.Language);
    Assert.True(decision.MustTurnCapsLockOff);

    // The user can turn Caps Lock off before the word ends.
    Assert.False(
      AssertCorrected(expected, typed, reason, Situation(typed), isCapsLockOn: true).MustTurnCapsLockOff);
  }

  [Fact]
  [Trait("Requirement", "FR-20")]
  [Trait("Requirement", "FR-22")]
  public void Decide_PhraseInCapitals_LeavesCapsLockOn()
  {
    var capsLockOn = Situation("GHBDTN") with { IsCapsLockOn = true };

    Assert.False(
      AssertCorrected("ПРИВЕТ", "GHBDTN", CorrectionReason.Algorithm, capsLockOn, isCapsLockOn: true).MustTurnCapsLockOff);
  }

  [Theory]
  [InlineData("ПРивет", "Привет", CorrectionReason.LetterCase)]
  [InlineData("GHbdtn", "Привет", CorrectionReason.Algorithm)]
  [InlineData("ЭТо", "Это", CorrectionReason.LetterCase)]
  [InlineData("HEllo", "Hello", CorrectionReason.LetterCase)]
  [InlineData("\"HEllo\"", "\"Hello\"", CorrectionReason.LetterCase)]
  [InlineData("HEllo,", "Hello,", CorrectionReason.LetterCase)]
  [Trait("Requirement", "FR-21")]
  public void Decide_LongShift_GivesOneCapital(string typed, string expected, CorrectionReason reason) =>
    Assert.False(
      AssertCorrected(expected, typed, reason, Situation(typed) with { IsCapsLockOn = true }).MustTurnCapsLockOff);

  // Acceptance criterion 18 of the PRD.
  [Theory]
  [InlineData("IEnumerable")]
  [InlineData("IEnumerable'")]
  [InlineData("КРаминор")]
  [Trait("Requirement", "FR-21")]
  [Trait("Requirement", "AL-4")]
  public void Decide_LongShiftInAnUnknownWord_KeepsTheLetterCase(string typed) => AssertSkipped(NotNeeded, typed);

  // The layout has its own proof, so the doubt about the letter case does not hold it back.
  [Theory]
  [InlineData("RHfvbyjh", "КРаминор", Language.Russian)]
  [InlineData("ШУтгьукфиду", "IEnumerable", Language.English)]
  [Trait("Requirement", "FR-21")]
  [Trait("Requirement", "AL-4")]
  public void Decide_LongShiftInAnUnknownWordInTheWrongLayout_CorrectsOnlyTheLayout(
    string typed, string expected, Language language) =>
    Assert.Equal(language, AssertCorrected(expected, typed, CorrectionReason.Algorithm).Language);

  // Capitals after a small letter are no name of a type, so Caps Lock needs no known word.
  [Fact]
  [Trait("Requirement", "FR-20")]
  public void Decide_AccidentalCapsLockInAnUnknownWord_IsCorrected() =>
    AssertCorrected("Краминор", "кРАМИНОР", CorrectionReason.LetterCase, isCapsLockOn: true);

  [Theory]
  [InlineData("МГц")]
  [InlineData("OAuth")]
  [InlineData("IOs")]
  [InlineData("DBContext")]
  [InlineData("ПРИВЕТ")]
  [Trait("Requirement", "FR-22")]
  [Trait("Requirement", "AL-4")]
  public void Decide_UnitOrTermOrIdentifier_KeepsItsLetterCase(string typed) =>
    Assert.False(Decide(typed, Situation(typed)).Decision.IsCorrection);

  [Fact]
  [Trait("Requirement", "FR-22")]
  public void Decide_TermTypedWithCapsLock_KeepsItsLetterCase() =>
    Assert.False(Decide("iOS", Situation("iOS"), isCapsLockOn: true).Decision.IsCorrection);

  [Theory]
  [InlineData('_', '\0')]
  [InlineData('/', '\0')]
  [InlineData('\0', '_')]
  [Trait("Requirement", "FR-17")]
  [Trait("Requirement", "FR-22")]
  public void Decide_PartOfAnIdentifier_KeepsItsLetterCase(char before, char after)
  {
    AssertCorrected("Hello", "HEllo", CorrectionReason.LetterCase);
    AssertSkipped(NotNeeded, "HEllo", Situation("HEllo") with { Surroundings = new(before, after) });
  }

  [Fact]
  [Trait("Requirement", "FR-23")]
  public void Decide_LetterCaseCorrectionOffOrCarefulMode_KeepsTheLetterCase()
  {
    var off = Situation("ПРивет") with { IsLetterCaseCorrectionOn = false };
    var careful = Situation("ПРивет") with { Mode = ApplicationMode.Careful };

    AssertSkipped(NotNeeded, "ПРивет", off);
    AssertSkipped(NotNeeded, "ПРивет", careful);

    // The layout is still corrected, with the letter case as typed.
    AssertCorrected("ПРивет", "GHbdtn", CorrectionReason.Algorithm, off with { ActiveLayout = Language.English });
    AssertCorrected("ПРивет", "GHbdtn", CorrectionReason.Algorithm, careful with { ActiveLayout = Language.English });
  }

  [Theory]
  [InlineData('/')]
  [InlineData('\\')]
  [InlineData('@')]
  [InlineData('_')]
  [InlineData('-')]
  [InlineData('#')]
  [InlineData('%')]
  [Trait("Requirement", "FR-17")]
  public void Decide_ShortWordAfterATechnicalMark_IsProtected(char before)
  {
    AssertCorrected("меч", "vtx", CorrectionReason.Algorithm);
    AssertSkipped(Protected, "vtx", Situation("vtx") with { Surroundings = new(before) });
  }

  [Theory]
  [InlineData('_', false)]
  [InlineData('@', false)]
  [InlineData('\\', false)]
  [InlineData('(', false)]
  [InlineData('/', true)]
  [InlineData('&', true)]
  [InlineData('!', true)]
  [InlineData(')', true)]
  [InlineData('-', true)]
  [Trait("Requirement", "FR-16")]
  [Trait("Requirement", "FR-17")]
  public void Decide_MarkAfterAShortWord_ProtectsOnlyIfItIsNoSentenceMarkInRussian(char after, bool isCorrected) =>
    Assert.Equal(isCorrected, Decide("vtx", Situation("vtx") with { Surroundings = new(After: after) }).Decision.IsCorrection);

  [Theory]
  [InlineData('/', "bkb", "или")]
  [InlineData('-', "xnj", "что")]
  [InlineData('-', "vtx", "меч")]
  [Trait("Requirement", "FR-17")]
  public void Decide_WordJoinedToARussianWord_IsUsualText(char before, string typed, string expected)
  {
    var situation = Situation(typed) with { Surroundings = new(before, JoinedLayout: Language.Russian) };

    AssertCorrected(expected, typed, CorrectionReason.Algorithm, situation);
  }

  [Fact]
  [Trait("Requirement", "FR-17")]
  public void Decide_PathAfterARussianFolder_IsProtected() =>
    AssertSkipped(
      Protected,
      "vtx",
      Situation("vtx") with { Surroundings = new('\\', JoinedLayout: Language.Russian), Phrase = Russian });

  [Fact]
  [Trait("Requirement", "FR-17")]
  public void Decide_EnglishWordAfterAMarkInTheRussianLayout_IsCorrected() =>
    AssertCorrected("api", "фзш", CorrectionReason.Algorithm, Situation("фзш") with { Surroundings = new('.') });

  [Theory]
  [InlineData("vtx2")]
  [InlineData("vtxVtx")]
  [InlineData("VTX")]
  [InlineData("vt.x")]
  [Trait("Requirement", "FR-17")]
  public void Decide_TechnicalShapeWithoutAProof_KeepsTheText(string typed) =>
    Assert.False(Decide(typed, Situation(typed)).Decision.IsCorrection);

  [Theory]
  [InlineData("ntvf2", "тема2")]
  [InlineData("NTVF", "ТЕМА")]
  [InlineData("XNJ", "ЧТО")]
  [InlineData("ФЗШ", "API")]
  [InlineData("сфьудСфыу", "camelCase")]
  [Trait("Requirement", "FR-17")]
  public void Decide_TechnicalShapeWithAProof_IsCorrected(string typed, string expected) =>
    AssertCorrected(expected, typed, CorrectionReason.Algorithm);

  [Fact]
  [Trait("Requirement", "FR-17")]
  public void Decide_ShortWordInCapitals_IsAnAbbreviationUnlessThePhraseIsInCapitals()
  {
    AssertSkipped(Protected, "VTX", Situation("VTX") with { Phrase = Russian });
    AssertCorrected("МЕЧ", "VTX", CorrectionReason.Algorithm, Situation("VTX") with { Phrase = RussianCapitals });
    AssertCorrected("МЕЧ", "VTX", CorrectionReason.Algorithm, isCapsLockOn: true);
  }

  [Fact]
  [Trait("Requirement", "FR-5")]
  public void Decide_ForeignLayout_CorrectsNothing()
  {
    AssertSkipped(SkipReason.ForeignLayout, "ghbdtn", new(ActiveLayout: null));
    AssertSkipped(SkipReason.ForeignLayout, "МЫ", new(ActiveLayout: null), CreateRules(Always("VS")));
  }

  [Theory]
  [InlineData("ghbdtn", null, "привет", Language.Russian)]
  [InlineData("руддщ", null, "hello", Language.English)]
  [InlineData("2024", Language.Russian, "2024", Language.Russian)]
  [InlineData("2024", null, "2024", Language.English)]
  [Trait("Requirement", "FR-5")]
  public void TryReadForeignInput_AnyKeys_GivesTheMoreProbableReading(
    string keys, Language? phrase, string expected, Language expectedLanguage)
  {
    var destination = new char[keys.Length];

    Assert.True(Corrector.TryReadForeignInput(TypedKeys.Of(keys), StandardLayouts.Both, phrase, destination, out var language));

    Assert.Equal(expected, new string(destination));
    Assert.Equal(expectedLanguage, language);
  }

  [Fact]
  [Trait("Requirement", "FR-5")]
  public void TryReadForeignInput_KeyWithoutACharacter_UsesTheLayoutThatHasAll()
  {
    // Only the Russian layout has the rouble sign.
    Assert.True(StandardLayouts.Russian.TryGetStroke('₽', out var rouble));
    var destination = new char[1];

    Assert.True(Corrector.TryReadForeignInput([rouble], StandardLayouts.Both, Language.English, destination, out var language));
    Assert.Equal(Language.Russian, language);
    Assert.Equal('₽', destination[0]);

    Assert.False(Corrector.TryReadForeignInput([default], StandardLayouts.Both, null, destination, out _));
    Assert.False(Corrector.TryReadForeignInput([], StandardLayouts.Both, null, destination, out _));
  }

  [Theory]
  [InlineData("ghbdtn", Language.Russian, false)]
  [InlineData("GHBDTN", Language.Russian, true)]
  [InlineData("gHBDTN", Language.Russian, false)]
  [InlineData("ПРИВЕТ", Language.Russian, true)]
  [InlineData("hello", Language.English, false)]
  [InlineData("МЫ", Language.English, true)]
  [Trait("Requirement", "AL-3")]
  [Trait("Requirement", "FR-57")]
  public void Decide_FinishedWord_GivesTheContextOfTheTextOnTheScreen(string typed, Language language, bool isInCapitals)
  {
    var decision = Decide(typed, Situation(typed), CreateRules(Always("VS")), isCapsLockOn: typed[0] == 'g' && typed[1] == 'H');

    Assert.Equal(new PhraseContext(language, isInCapitals), decision.Decision.Phrase);
  }

  [Fact]
  [Trait("Requirement", "AL-3")]
  public void Decide_WordThatSaysNothingReliable_KeepsTheContext()
  {
    var capitals = Situation("") with { Phrase = RussianCapitals };

    Assert.Equal(RussianCapitals, Decide("2024", capitals).Decision.Phrase);
    Assert.Equal(Russian, Decide("руддщ", Inside("руддщ") with { Phrase = Russian }).Decision.Phrase);

    // Two protected words must not become a reason to correct the next one.
    var first = Decide("VTX", Situation("VTX")).Decision;
    Assert.Equal(default, first.Phrase);
    AssertSkipped(Protected, "VTX", Situation("VTX") with { Phrase = first.Phrase });
  }

  [Fact]
  [Trait("Requirement", "FR-57")]
  public void Decide_OneCapitalLetter_CountsOnlyAfterCapitals()
  {
    Assert.False(Decide("Я", Situation("Я")).Decision.Phrase.IsInCapitals);
    Assert.True(Decide("Я", Situation("Я") with { Phrase = RussianCapitals }).Decision.Phrase.IsInCapitals);
  }

  [Fact]
  [Trait("Requirement", "SEC-2")]
  public void ToString_AnyType_HidesTheText()
  {
    var situation = Situation("ghbdtn") with { Surroundings = new('@', '\\', Language.English) };
    var text = situation.ToString() + situation.Surroundings + Decide("ghbdtn", situation).Decision;

    Assert.DoesNotContain("ghbdtn", text, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain("привет", text, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain('@', text);
    Assert.DoesNotContain('\\', text);
  }

  [Fact]
  [Trait("Requirement", "SEC-2")]
  public void Decide_ShortDestination_ThrowsWithoutTheText()
  {
    var exception = Assert.Throws<ArgumentException>(
      () => Corrector.Decide(TypedKeys.Of("ghbdtn"), StandardLayouts.Both, NoRules, Situation("ghbdtn"), new char[5]));

    Assert.Equal("destination", exception.ParamName);
    Assert.DoesNotContain("ghbdtn", exception.Message, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  [Trait("Requirement", "NFR-1")]
  [Trait("Requirement", "NFR-2")]
  public void Decide_AnyWord_AllocatesNothing()
  {
    var rules = CreateRules(Always("VS"), Keep("DBase"));
    var words = "привет ghbdtn МЫ DBase ПРивет vtx2 сфьудСфыу".Split(' ')
      .Select(word => (Keys: TypedKeys.Of(word), Situation: Situation(word)))
      .ToArray();
    var destination = new char[16];

    Allocations.AssertNone(() =>
    {
      foreach (var (keys, situation) in words)
      {
        Corrector.Decide(keys, StandardLayouts.Both, rules, situation, destination);
        Corrector.Decide(keys, StandardLayouts.Both, rules, situation with { Moment = WordMoment.InsideWord }, destination);
        Corrector.TryReadForeignInput(keys, StandardLayouts.Both, null, destination, out _);
      }
    });
  }

  [Theory]
  [InlineData("ghbdtn", "привет")]
  [InlineData("k.,k.", "люблю")]
  [InlineData("руддщ", "hello")]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "FR-10")]
  public void Decide_PossiblePartIsALongKnownWord_CorrectsTheLayout(string typed, string expected)
  {
    var decision = AssertCorrected(expected, typed, CorrectionReason.Algorithm, Part(typed));
    AssertCorrected(expected, typed, CorrectionReason.Algorithm, Part(typed) with { Moment = WordMoment.InsideWord });

    Assert.Equal(decision.Language, decision.Phrase.Language);
  }

  [Fact]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "FR-21")]
  public void Decide_LongShiftInAPossiblePart_CorrectsTheLetterCaseOnlyWithTheLayout()
  {
    AssertCorrected("Привет", "GHbdtn", CorrectionReason.Algorithm, Part("GHbdtn"));
    AssertCorrected("ПРивет", "GHbdtn", CorrectionReason.Algorithm, Part("GHbdtn") with { Moment = WordMoment.InsideWord });
    AssertCorrected("Привет", "ПРивет", CorrectionReason.LetterCase, Part("ПРивет") with { IsLayoutCorrected = true });

    AssertSkipped(NotNeeded, "ПРивет", Part("ПРивет"));
    AssertSkipped(
      NotNeeded, "ПРивет", Part("ПРивет") with { IsLayoutCorrected = true, Moment = WordMoment.InsideWord });
  }

  /// <summary>Each of them would be changed or would tell the language of the phrase if it were certainly a whole word.</summary>
  [Theory]
  [InlineData("ntvf", LowConfidence)]
  [InlineData("xnj", LowConfidence)]
  [InlineData("rhfvbyjh", LowConfidence)]
  [InlineData("привет", NotNeeded)]
  [InlineData("ПРивет", NotNeeded)]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "AL-3")]
  [Trait("Requirement", "AL-4")]
  public void Decide_AnyOtherPossiblePart_KeepsTheTextAndThePhrase(string typed, SkipReason reason)
  {
    var whole = Decide(typed, Situation(typed)).Decision;
    Assert.True(whole.IsCorrection || whole.Phrase != default);

    AssertSkipped(reason, typed, Part(typed));
    Assert.Equal(default, Decide(typed, Part(typed)).Decision.Phrase);
  }

  [Fact]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "FR-10")]
  public void Decide_PossiblePartIsOnlyTheBeginningOfAWord_WaitsForTheWholeWord()
  {
    AssertCorrected("приве", "ghbdt", CorrectionReason.Algorithm, Inside("ghbdt"));

    AssertSkipped(LowConfidence, "ghbdt", Part("ghbdt") with { Moment = WordMoment.InsideWord });
  }

  [Theory]
  [InlineData("DBase", "ВИфыу")]
  [InlineData("hello", "руддщ")]
  [InlineData("VS", "МЫ")]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-60")]
  public void Decide_AlwaysRuleForAPossiblePart_KeepsTheTextAndThePhrase(string variant, string typed)
  {
    var rules = CreateRules(Always(variant));
    AssertCorrected(variant, typed, CorrectionReason.Rule, rules: rules);

    AssertSkipped(SkipReason.Rule, typed, Part(typed), rules);
    Assert.Equal(default, Decide(typed, Part(typed), rules).Decision.Phrase);
  }

  [Fact]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-60")]
  public void Decide_DoNotCorrectRuleForAPossiblePart_KeepsTheTextAndThePhrase()
  {
    AssertSkipped(SkipReason.Rule, "ghbdtn", Part("ghbdtn"), CreateRules(Keep("ghbdtn")));

    Assert.Equal(default, Decide("ghbdtn", Part("ghbdtn"), CreateRules(Keep("ghbdtn"))).Decision.Phrase);
  }

  private static CorrectionSituation Part(string typed) => Situation(typed) with { MayBePart = true };

  private static CorrectionSituation Situation(string typed) => new(TypedKeys.LanguageOf(typed));

  private static CorrectionSituation Inside(string typed) => Situation(typed) with { Moment = WordMoment.InsideWord };

  private static CorrectionDecision AssertCorrected(
    string expected,
    string typed,
    CorrectionReason reason,
    CorrectionSituation? situation = null,
    WordRuleSet? rules = null,
    bool isCapsLockOn = false)
  {
    var (decision, text) = Decide(typed, situation ?? Situation(typed), rules, isCapsLockOn);

    Assert.True(decision.IsCorrection);
    Assert.Equal(expected, text);
    Assert.Equal(reason, decision.Reason);
    Assert.Null(decision.SkipReason);
    return decision;
  }

  private static void AssertSkipped(
    SkipReason reason, string typed, CorrectionSituation? situation = null, WordRuleSet? rules = null)
  {
    var (decision, text) = Decide(typed, situation ?? Situation(typed), rules);

    Assert.Equal(reason, decision.SkipReason);
    Assert.False(decision.IsCorrection);
    Assert.Null(decision.Reason);
    Assert.Null(decision.Language);
    Assert.False(decision.MustTurnCapsLockOff);
    Assert.All(text, character => Assert.Equal('\0', character));
  }

  private static (CorrectionDecision Decision, string Text) Decide(
    string typed, CorrectionSituation situation, WordRuleSet? rules = null, bool isCapsLockOn = false)
  {
    var destination = new char[typed.Length];
    var decision = Corrector.Decide(
      TypedKeys.Of(typed, isCapsLockOn), StandardLayouts.Both, rules ?? NoRules, situation, destination);

    return (decision, new string(destination));
  }

  private static WordRuleSet CreateRules(params WordRule[] rules)
  {
    Assert.True(WordRuleSet.TryCreate(rules, StandardLayouts.Both, out var set, out _));
    return set;
  }

  private static WordRule Always(string text) => CreateRule(text, WordRuleAction.AlwaysThisVariant);

  private static WordRule Keep(string text) => CreateRule(text, WordRuleAction.DoNotCorrect);

  private static WordRule CreateRule(string text, WordRuleAction action)
  {
    Assert.True(WordRule.TryCreate(text, action, out var rule, out _));
    return rule;
  }
}
