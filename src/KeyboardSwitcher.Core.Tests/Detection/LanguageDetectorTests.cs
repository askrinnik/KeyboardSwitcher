using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Tests.Layouts;

namespace KeyboardSwitcher.Core.Tests.Detection;

public class LanguageDetectorTests
{
  private static readonly LanguageModel RussianModel = TestLanguageModel.Create(
    Language.Russian,
    new Dictionary<string, double>
    {
      ["привет"] = 12,
      ["люблю"] = 13,
      ["тебя"] = 14,
      ["объем"] = 9,
      ["еще"] = 14,
      ["кое"] = 9,
      ["что"] = 16,
      ["беру"] = 11,
      ["руку"] = 11,
      ["редкость"] = 0,
      ["иет"] = 5.2,
      ["тем"] = 12,
      ["люся"] = 5,
      ["кпи"] = 6.5,
      ["мы"] = 15,
      ["в"] = 17,
      ["с"] = 16,
      ["об"] = 14,
      ["ж"] = 10,
      ["эх"] = 10,
    },
    terms: [],
    unknown: ["шмякнувшись", "оце", "ук"]);

  private static readonly LanguageModel EnglishModel = TestLanguageModel.Create(
    Language.English,
    new Dictionary<string, double>
    {
      ["hello"] = 12,
      ["world"] = 12,
      ["the"] = 17,
      ["don't"] = 15,
      ["here"] = 14,
      ["he"] = 15,
      ["it"] = 16,
      ["a"] = 16,
    },
    terms: ["rgb", "jwt"],
    unknown: ["kraminor", "htlrjcnm"]);

  private static readonly LanguageDetector Detector = new(RussianModel, EnglishModel);

  [Theory]
  [InlineData("ghbdtn", Language.Russian)]
  [InlineData("GHBDTN", Language.Russian)]
  [InlineData("руддщ", Language.English)]
  [InlineData("РУддщ", Language.English)]
  [Trait("Requirement", "AL-1")]
  public void Decide_KnownWordInTheWrongLayout_JustifiesTheCorrection(string typed, Language meant)
  {
    var decision = Decide(typed);

    Assert.Equal(meant, decision.Language);
    Assert.True(decision.IsCorrectionJustified);
  }

  [Theory]
  [InlineData("привет", Language.English)]
  [InlineData("hello", Language.Russian)]
  [InlineData("редкость", Language.English)]
  [InlineData("беру", Language.English)]
  [Trait("Requirement", "AL-4")]
  public void Decide_CorrectWordAfterTheOtherLanguage_KeepsTheText(string typed, Language phrase) =>
    Assert.False(Decide(typed, phrase).IsCorrectionJustified);

  [Fact]
  [Trait("Requirement", "AL-1")]
  [Trait("Requirement", "AL-4")]
  public void Decide_TwoKnownWords_GivesTheDifferenceOfTheirFrequencies()
  {
    var decision = Decide("руку");

    Assert.Equal(new LanguageDecision(Language.English, 14 - 11, IsCorrectionJustified: false), decision);
  }

  [Fact]
  [Trait("Requirement", "AL-3")]
  public void Decide_Context_MovesTheMarginToItsLanguage()
  {
    var english = Decide("руку", Language.English);
    var russian = Decide("руку", Language.Russian);

    Assert.Equal(new LanguageDecision(Language.English, 3 + 3, IsCorrectionJustified: true), english);

    // Without a difference no language is better.
    Assert.Equal(default, russian);
  }

  [Fact]
  [Trait("Requirement", "AL-4")]
  public void Decide_MarginEqualToTheThreshold_KeepsTheText()
  {
    Assert.False(Decide("руку", options: new() { EndOfWordThreshold = 3 }).IsCorrectionJustified);
    Assert.True(Decide("руку", options: new() { EndOfWordThreshold = 2.9 }).IsCorrectionJustified);
  }

  [Fact]
  [Trait("Requirement", "AL-5")]
  public void Decide_CarefulMode_UsesItsOwnThreshold()
  {
    // The margin is 6, between both thresholds.
    Assert.True(Decide("руку", Language.English).IsCorrectionJustified);
    Assert.False(Decide("руку", Language.English, strictness: DetectionStrictness.Careful).IsCorrectionJustified);
    Assert.True(Decide("ghbdtn", strictness: DetectionStrictness.Careful).IsCorrectionJustified);
  }

  [Theory]
  [InlineData("лкфьштщк", Language.English)]
  [InlineData("ivzryedibcm", Language.Russian)]
  [Trait("Requirement", "AL-2")]
  public void Decide_UnknownWordInTheWrongLayout_UsesTheTrigrams(string typed, Language meant)
  {
    var decision = Decide(typed);

    Assert.Equal(meant, decision.Language);
    Assert.True(decision.IsCorrectionJustified);
  }

  [Theory]
  [InlineData("kraminor", Language.Russian)]
  [InlineData("шмякнувшись", Language.English)]
  [InlineData("xyzzy", null)]
  [Trait("Requirement", "AL-2")]
  [Trait("Requirement", "AL-4")]
  public void Decide_UnknownWordInTheRightLayout_KeepsTheText(string typed, Language? phrase) =>
    Assert.False(Decide(typed, phrase).IsCorrectionJustified);

  [Fact]
  [Trait("Requirement", "AL-2")]
  public void Decide_LongUnknownWordAgainstARareWord_DoesNotLoseByItsLength()
  {
    // The Russian reading "редкость" is known without a count.
    var decision = Decide("htlrjcnm");

    Assert.False(decision.IsCorrectionJustified);
    Assert.InRange(decision.Margin, 0, 2);
  }

  [Theory]
  [InlineData("btn", null)]
  [InlineData("btn", Language.Russian)]
  [InlineData("(btn)", Language.Russian)]
  [Trait("Requirement", "AL-4")]
  public void Decide_ShortUnknownWordAgainstARareWord_KeepsTheText(string typed, Language? phrase)
  {
    Assert.False(Decide(typed, phrase).IsCorrectionJustified);
    Assert.True(Decide(typed, phrase, options: new() { MaxAbbreviationLetters = 2 }).IsCorrectionJustified);
    Assert.True(Decide(typed, phrase, options: new() { AbbreviationRivalMinimum = 5 }).IsCorrectionJustified);
  }

  // A usual word, a technical term, and a rare word of four letters with one of them on a mark key.
  [Theory]
  [InlineData("ntv")]
  [InlineData("оце")]
  [InlineData("k.cz")]
  [Trait("Requirement", "AL-4")]
  [Trait("Requirement", "FR-16")]
  public void Decide_ShortUnknownWordAgainstABetterRival_IsStillCorrected(string typed) =>
    Assert.True(Decide(typed).IsCorrectionJustified);

  [Fact]
  [Trait("Requirement", "AL-4")]
  public void Decide_UnknownResult_NeedsAHigherMargin()
  {
    var options = new DetectionOptions { EndOfWordThreshold = 0, UnknownWordThreshold = 100 };

    Assert.False(Decide("лкфьштщк", options: options).IsCorrectionJustified);
    Assert.True(Decide("руддщ", options: options).IsCorrectionJustified);
  }

  [Theory]
  [InlineData("d", "в")]
  [InlineData("vs", "мы")]
  [InlineData("j,", "об")]
  [InlineData("ше", "it")]
  [InlineData("ф", "a")]
  [InlineData("рую", "he.")]
  [Trait("Requirement", "AL-6")]
  public void Decide_ShortWord_NeedsTheContextOfItsLanguage(string typed, string meant)
  {
    var language = LanguageOf(meant);

    Assert.True(Decide(typed, language).IsCorrectionJustified);
    Assert.False(Decide(typed).IsCorrectionJustified);
    Assert.False(Decide(typed, OtherThan(language)).IsCorrectionJustified);
    Assert.Equal(language, Decide(typed).Language);
  }

  [Theory]
  [InlineData("d", true)]
  [InlineData("vs", true)]
  [InlineData("j,", true)]
  [InlineData("ф", true)]
  [InlineData("\"{", false)]
  [Trait("Requirement", "AL-6")]
  public void Decide_ShortWordWithoutAContextButWithEnoughFrequency_IsJustifiedOnlyForAFrequentWord(
    string typed, bool isJustified)
  {
    var keys = Keys(typed, LanguageOf(typed));
    var active = LanguageOf(typed);

    Assert.False(Detector.Decide(keys, StandardLayouts.Both, new(active)).IsCorrectionJustified);
    Assert.Equal(
      isJustified,
      Detector.Decide(keys, StandardLayouts.Both, new(active, IsFrequencyEnough: true)).IsCorrectionJustified);
  }

  [Theory]
  [InlineData("er", Language.Russian)]
  [InlineData("c++", Language.Russian)]
  [InlineData("d3", Language.Russian)]
  [Trait("Requirement", "AL-6")]
  public void Decide_ShortWordOutsideTheDictionary_KeepsTheText(string typed, Language phrase)
  {
    // "ук" looks like a word, "с++" and "в3" contain one, but the dictionary has none of them.
    var decision = Decide(typed, phrase, options: new() { EndOfWordThreshold = 0, UnknownWordThreshold = 0 });

    Assert.Equal(phrase, decision.Language);
    Assert.False(decision.IsCorrectionJustified);
  }

  [Theory]
  [InlineData("hello,")]
  [InlineData("\"hello\"")]
  [InlineData("'hello'")]
  [InlineData("[hello]")]
  [InlineData("hello...")]
  [InlineData("don't")]
  [Trait("Requirement", "FR-16")]
  public void Decide_EnglishWordWithMarks_IsFoundInBothLayouts(string text)
  {
    var keys = Keys(text, Language.English);

    Assert.False(Detector.Decide(keys, StandardLayouts.Both, new(Language.English, Language.Russian)).IsCorrectionJustified);
    Assert.True(Detector.Decide(keys, StandardLayouts.Both, new(Language.Russian)).IsCorrectionJustified);
  }

  [Theory]
  [InlineData("k.,k.", "люблю")]
  [InlineData("nt,z", "тебя")]
  [InlineData("j,]`v", "объём")]
  [InlineData("to`", "ещё")]
  [InlineData("rjt-xnj", "кое-что")]
  [Trait("Requirement", "FR-16")]
  public void Decide_RussianWordOnMarkKeys_IsFoundInBothLayouts(string typed, string meant)
  {
    Assert.Equal(Keys(meant, Language.Russian), Keys(typed, Language.English));

    Assert.True(Decide(typed).IsCorrectionJustified);
    Assert.False(Decide(meant, Language.English).IsCorrectionJustified);
  }

  [Theory]
  [InlineData("hello,world")]
  [InlineData("e.g.")]
  [InlineData("the,")]
  [Trait("Requirement", "FR-16")]
  [Trait("Requirement", "AL-4")]
  public void Decide_EnglishTextWithMarks_KeepsTheText(string typed) =>
    Assert.False(Decide(typed, Language.Russian).IsCorrectionJustified);

  [Fact]
  [Trait("Requirement", "FR-16")]
  public void Decide_MarkOnTheWrongSide_IsEvidenceAgainstTheReading()
  {
    // The keys of "беру" type ",the", and "the" is much more frequent.
    var decision = Decide("беру");

    Assert.Equal(new LanguageDecision(Language.Russian, 11 - (17 - 10), IsCorrectionJustified: false), Round(decision));
  }

  [Theory]
  [InlineData("rgb", Language.Russian, false)]
  [InlineData("jwt", Language.Russian, false)]
  [InlineData("оце", null, true)]
  [Trait("Requirement", "AL-1")]
  public void Decide_TechnicalTermWithoutFrequency_CountsAsAUsualWord(string typed, Language? phrase, bool isCorrected) =>
    Assert.Equal(isCorrected, Decide(typed, phrase).IsCorrectionJustified);

  [Theory]
  [InlineData("ghbd", true)]
  [InlineData("k.,k", true)]
  [InlineData("nt,z", true)]
  [InlineData("рудд", true)]
  [InlineData("ghb", false)]
  [InlineData("рук", false)]
  [InlineData("here", false)]
  [InlineData("руку", false)]
  [InlineData("при", false)]
  [InlineData("привед", false)]
  [InlineData("ghbdtl", false)]
  [Trait("Requirement", "FR-10")]
  public void Decide_InsideAWord_CorrectsOnlyAClearBeginning(string typed, bool isCorrected) =>
    Assert.Equal(isCorrected, Decide(typed, moment: WordMoment.InsideWord).IsCorrectionJustified);

  [Fact]
  [Trait("Requirement", "FR-10")]
  [Trait("Requirement", "AL-5")]
  public void Decide_InsideAWord_UsesItsOwnLimits()
  {
    Assert.False(Decide("ghbd", moment: WordMoment.InsideWord, options: new() { MinInsideWordLetters = 5 }).IsCorrectionJustified);
    Assert.True(Decide("ghb", moment: WordMoment.InsideWord, options: new() { MinInsideWordLetters = 3 }).IsCorrectionJustified);
    Assert.False(Decide("ghbd", moment: WordMoment.InsideWord, options: new() { InsideWordThreshold = 100 }).IsCorrectionJustified);
  }

  [Fact]
  [Trait("Requirement", "FR-10")]
  public void Decide_WordOfTheActiveLanguageHasThePrefix_WaitsForTheEnd()
  {
    // "her" can become "here", although "рук" is more probable here than the threshold demands.
    var options = new DetectionOptions { MinInsideWordLetters = 3, InsideWordThreshold = 0, EndOfWordThreshold = 0 };
    var decision = Decide("her", Language.Russian, WordMoment.InsideWord, options: options);

    Assert.Equal(Language.Russian, decision.Language);
    Assert.False(decision.IsCorrectionJustified);
  }

  [Fact]
  [Trait("Requirement", "FR-40")]
  public void Decide_InsideAWordInTheCarefulMode_KeepsTheText() =>
    Assert.False(Decide("ghbdtn", moment: WordMoment.InsideWord, strictness: DetectionStrictness.Careful).IsCorrectionJustified);

  [Theory]
  [InlineData("")]
  [InlineData("2024")]
  [InlineData("-")]
  [InlineData("+=")]
  [Trait("Requirement", "AL-4")]
  public void Decide_NoLetterInAnyReading_GivesNoLanguage(string typed) =>
    Assert.Equal(default, Decide(typed, Language.Russian));

  [Theory]
  [InlineData(";")]
  [InlineData("'[")]
  [InlineData("...")]
  [Trait("Requirement", "FR-16")]
  [Trait("Requirement", "AL-4")]
  public void Decide_OnlyMarksTyped_KeepsTheText(string typed) =>
    Assert.False(Decide(typed, Language.Russian).IsCorrectionJustified);

  [Fact]
  [Trait("Requirement", "AL-4")]
  public void Decide_KeyWithoutACharacter_KeepsTheText()
  {
    KeyStroke[] keys = [.. Keys("ghbdtn", Language.English), new(new PhysicalKey(0x7F))];

    var decision = Detector.Decide(keys, StandardLayouts.Both, new(Language.English));

    Assert.Equal(Language.Russian, decision.Language);
    Assert.False(decision.IsCorrectionJustified);
  }

  [Fact]
  [Trait("Requirement", "AL-4")]
  public void Decide_VeryLongInput_ComparesButKeepsTheText()
  {
    var decision = Decide(string.Concat(Enumerable.Repeat("ghbdtn-", 100)));

    Assert.Equal(Language.Russian, decision.Language);
    Assert.False(decision.IsCorrectionJustified);
  }

  [Fact]
  [Trait("Requirement", "FR-5")]
  public void Decide_ActiveLayout_ChangesOnlyTheCorrection()
  {
    var keys = Keys("ghbdtn", Language.English);
    var none = Detector.Decide(keys, StandardLayouts.Both, new(ActiveLayout: null));
    var english = Detector.Decide(keys, StandardLayouts.Both, new(Language.English));
    var russian = Detector.Decide(keys, StandardLayouts.Both, new(Language.Russian));

    Assert.Equal(Language.Russian, none.Language);
    Assert.False(none.IsCorrectionJustified);
    Assert.Equal(none, russian);
    Assert.Equal(none with { IsCorrectionJustified = true }, english);
  }

  [Fact]
  [Trait("Requirement", "NFR-1")]
  [Trait("Requirement", "NFR-2")]
  public void Decide_AnyWord_AllocatesNothing()
  {
    KeyStroke[][] words =
    [
      Keys("ghbdtn", Language.English), Keys("k.,k.", Language.English), Keys("kraminor", Language.English), Keys("2024", Language.English),
    ];

    Allocations.AssertNone(() => DecideAll(words));
  }

  [Fact]
  [Trait("Requirement", "SEC-2")]
  public void ToString_Decision_ShowsOnlyLanguageAndMargin()
  {
    var text = Decide("ghbdtn").ToString();

    Assert.Contains(nameof(Language.Russian), text, StringComparison.Ordinal);
    Assert.DoesNotContain("ghbdtn", text, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain("привет", text, StringComparison.OrdinalIgnoreCase);
  }

  private static void DecideAll(KeyStroke[][] words)
  {
    foreach (var word in words)
    {
      Detector.Decide(word, StandardLayouts.Both, new(Language.English, Language.Russian));
      Detector.Decide(word, StandardLayouts.Both, new(Language.English, Moment: WordMoment.InsideWord));
    }
  }

  /// <summary>Types the text in the layout of its own letters and makes this layout active.</summary>
  private static LanguageDecision Decide(
    string typed,
    Language? phrase = null,
    WordMoment moment = WordMoment.EndOfWord,
    DetectionStrictness strictness = DetectionStrictness.Normal,
    DetectionOptions? options = null)
  {
    var active = LanguageOf(typed);
    var detector = options is null ? Detector : new LanguageDetector(RussianModel, EnglishModel, options);

    return detector.Decide(Keys(typed, active), StandardLayouts.Both, new(active, phrase, moment, strictness));
  }

  private static LanguageDecision Round(LanguageDecision decision) => decision with { Margin = Math.Round(decision.Margin, 6) };

  private static KeyStroke[] Keys(string text, Language language)
  {
    var keys = new KeyStroke[text.Length];
    Assert.True(StandardLayouts.Both[language].TryGetStrokes(text, keys));

    return keys;
  }

  private static Language LanguageOf(string text) =>
    text.Any(character => character is (>= 'А' and <= 'я') or 'ё') ? Language.Russian : Language.English;

  private static Language OtherThan(Language language) =>
    language == Language.Russian ? Language.English : Language.Russian;
}
