using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Tests.Layouts;

namespace KeyboardSwitcher.Core.Tests.Correction;

public class LetterCaseCorrectorTests
{
  private const LetterCaseCorrection None = LetterCaseCorrection.None;
  private const LetterCaseCorrection CapsLock = LetterCaseCorrection.CapsLock;
  private const LetterCaseCorrection LongShift = LetterCaseCorrection.LongShift;
  private const LetterCaseCorrection PossibleLongShift = LetterCaseCorrection.PossibleLongShift;

  [Theory]
  [InlineData("пРИВЕТ", "Привет")]
  [InlineData("эТО", "Это")]
  [InlineData("hELLO", "Hello")]
  [InlineData("tHE", "The")]
  [Trait("Requirement", "FR-20")]
  public void Correct_CapsLockWithShiftOnTheFirstLetter_GivesOneCapital(string word, string expected) =>
    AssertCorrected(CapsLock, expected, word, isCapsLockOn: true);

  [Theory]
  [InlineData("пРИВЕТ")]
  [InlineData("iOS")]
  [InlineData("eBAY")]
  [Trait("Requirement", "FR-20")]
  [Trait("Requirement", "AL-4")]
  public void Correct_FirstLetterSmallWithoutCapsLock_IsUnchanged(string word) => AssertUnchanged(word);

  [Fact]
  [Trait("Requirement", "FR-20")]
  [Trait("Requirement", "AL-4")]
  public void Correct_CapsLockOnlyForAPartOfTheWord_IsUnchanged()
  {
    var withCapsLock = TypedKeys.Of("iOS", isCapsLockOn: true);
    var withoutCapsLock = TypedKeys.Of("iOS", isCapsLockOn: false);

    AssertUnchanged("iOS", [withoutCapsLock[0], .. withCapsLock[1..]]);
    AssertUnchanged("iOS", [.. withCapsLock[..2], withoutCapsLock[2]]);
  }

  [Theory]
  [InlineData("ПРивет", "Привет")]
  [InlineData("ТЕст", "Тест")]
  [InlineData("HEllo", "Hello")]
  [InlineData("CLass", "Class")]
  [Trait("Requirement", "FR-21")]
  public void Correct_TwoCapitalsThenSmallLetters_GivesOneCapital(string word, string expected) =>
    AssertCorrected(LongShift, expected, word);

  [Theory]
  [InlineData("ПРиВет")]
  [InlineData("ПРивеТ")]
  [InlineData("ПРИвет")]
  [InlineData("HEllO")]
  [Trait("Requirement", "FR-21")]
  public void Correct_AnotherCapitalAfterTwoCapitals_IsUnchanged(string word) => AssertUnchanged(word);

  [Theory]
  [InlineData("ЭТо", "Это")]
  [InlineData("ОНа", "Она")]
  [InlineData("THe", "The")]
  [InlineData("МГц", "Мгц")]
  [Trait("Requirement", "FR-21")]
  [Trait("Requirement", "AL-4")]
  public void Correct_TwoCapitalsAndOneSmallLetter_NeedsConfirmation(string word, string expected) =>
    AssertCorrected(PossibleLongShift, expected, word);

  [Theory]
  [InlineData("IDs")]
  [InlineData("PCs")]
  [InlineData("IDs,")]
  [Trait("Requirement", "FR-21")]
  [Trait("Requirement", "AL-4")]
  public void Correct_PluralOfAnAbbreviation_IsUnchanged(string word) => AssertUnchanged(word);

  [Theory]
  [InlineData("ПРИВЕТ")]
  [InlineData("HTTP")]
  [InlineData("DBContext")]
  [InlineData("camelCase")]
  [InlineData("GitHub")]
  [InlineData("Привет")]
  [InlineData("hello")]
  [Trait("Requirement", "FR-22")]
  public void Correct_OtherShape_IsUnchanged(string word)
  {
    AssertUnchanged(word);
    AssertUnchanged(word, isCapsLockOn: true);
  }

  [Theory]
  [InlineData("")]
  [InlineData("я")]
  [InlineData("Я")]
  [InlineData("пР")]
  [InlineData("ПР")]
  [InlineData("\"пР,")]
  [InlineData("...")]
  [Trait("Requirement", "AL-4")]
  public void Correct_FewerThanThreeLetters_IsUnchanged(string word)
  {
    AssertUnchanged(word);
    AssertUnchanged(word, isCapsLockOn: true);
  }

  [Theory]
  [InlineData("\"пРИВЕТ,", "\"Привет,", true, CapsLock)]
  [InlineData("(hELLO)", "(Hello)", true, CapsLock)]
  [InlineData("<hELLO>", "<Hello>", true, CapsLock)]
  [InlineData("кОЕ-", "Кое-", true, CapsLock)]
  [InlineData("\"ПРивет!\"", "\"Привет!\"", false, LongShift)]
  [InlineData("ЭТо,", "Это,", false, PossibleLongShift)]
  [Trait("Requirement", "FR-16")]
  public void Correct_MarksAtTheEdges_StayAsTheyAre(
    string word,
    string expected,
    bool isCapsLockOn,
    LetterCaseCorrection correction) =>
    AssertCorrected(correction, expected, word, isCapsLockOn);

  [Theory]
  [InlineData("жЕЛЕЗО", "Железо", true, CapsLock)]
  [InlineData("эТОТ", "Этот", true, CapsLock)]
  [InlineData("ёЖИК", "Ёжик", true, CapsLock)]
  [InlineData("лЮБОВЬ", "Любовь", true, CapsLock)]
  [InlineData("хЛЕБ", "Хлеб", true, CapsLock)]
  [InlineData("ОБъезд", "Объезд", false, LongShift)]
  [InlineData("ЮЖный", "Южный", false, LongShift)]
  [Trait("Requirement", "FR-16")]
  public void Correct_LettersOnPunctuationKeys_AreLetters(
    string word,
    string expected,
    bool isCapsLockOn,
    LetterCaseCorrection correction) =>
    AssertCorrected(correction, expected, word, isCapsLockOn);

  [Fact]
  [Trait("Requirement", "FR-16")]
  [Trait("Requirement", "FR-20")]
  public void Correct_SameKeysInBothReadings_UsesTheReadingOfTheCaller()
  {
    var strokes = TypedKeys.Of("жЕЛЕЗО", isCapsLockOn: true);
    var english = new char[strokes.Length];
    StandardLayouts.English.Read(strokes, english);

    // The first key is a mark in English, so only capitals are left there.
    Assert.Equal(":TKTPJ", new string(english));
    AssertUnchanged(":TKTPJ", strokes);
    AssertCorrected(CapsLock, "Железо", "жЕЛЕЗО", strokes);
  }

  [Theory]
  [InlineData("пРИ1ВЕТ")]
  [InlineData("пРИВЕТ1")]
  [InlineData("1ПРивет")]
  [InlineData("ПРив_ет")]
  [InlineData("dON'T")]
  [InlineData("hELLO+")]
  [InlineData("кОЕ-ЧТО")]
  [Trait("Requirement", "FR-16")]
  [Trait("Requirement", "AL-4")]
  public void Correct_OtherCharacterInTheWord_IsUnchanged(string word)
  {
    AssertUnchanged(word);
    AssertUnchanged(word, isCapsLockOn: true);
  }

  [Fact]
  [Trait("Requirement", "AL-4")]
  public void Correct_KeyWithoutACharacter_IsUnchanged()
  {
    var strokes = TypedKeys.Of("пРИВЕТ", isCapsLockOn: true);

    AssertUnchanged("пРИ" + KeyboardLayout.NoCharacter + "ЕТ", strokes);
    AssertUnchanged("пРИВЕ" + KeyboardLayout.NoCharacter, strokes);
  }

  [Fact]
  [Trait("Requirement", "FR-20")]
  public void Correct_DestinationIsTheWord_CorrectsInPlace()
  {
    var word = "пРИВЕТ".ToCharArray();

    Assert.Equal(CapsLock, LetterCaseCorrector.Correct(word, TypedKeys.Of("пРИВЕТ", isCapsLockOn: true), word));
    Assert.Equal("Привет", new string(word));
  }

  [Fact]
  [Trait("Requirement", "SEC-2")]
  public void Correct_WrongLengths_ThrowsWithoutTheText()
  {
    var strokes = TypedKeys.Of("ПРивет", isCapsLockOn: false);

    var noKey = Assert.Throws<ArgumentException>(
      () => LetterCaseCorrector.Correct("ПРивет", strokes.AsSpan(1), new char[6]));
    var noSpace = Assert.Throws<ArgumentException>(
      () => LetterCaseCorrector.Correct("ПРивет", strokes, new char[5]));

    Assert.Equal("strokes", noKey.ParamName);
    Assert.Equal("destination", noSpace.ParamName);
    Assert.DoesNotContain("ПРивет", noKey.Message + noSpace.Message, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  [Trait("Requirement", "NFR-1")]
  public void Correct_AnyShape_AllocatesNothing()
  {
    var capsLockStrokes = TypedKeys.Of("пРИВЕТ", isCapsLockOn: true);
    var shiftStrokes = TypedKeys.Of("ПРивет", isCapsLockOn: false);
    var destination = new char[6];
    Allocations.AssertNone(CorrectAll);

    void CorrectAll()
    {
      LetterCaseCorrector.Correct("пРИВЕТ", capsLockStrokes, destination);
      LetterCaseCorrector.Correct("ПРивет", shiftStrokes, destination);
      LetterCaseCorrector.Correct("привет", shiftStrokes, destination);
    }
  }

  private static void AssertCorrected(
    LetterCaseCorrection correction,
    string expected,
    string word,
    bool isCapsLockOn = false) =>
    AssertCorrected(correction, expected, word, TypedKeys.Of(word, isCapsLockOn));

  private static void AssertCorrected(
    LetterCaseCorrection correction,
    string expected,
    string word,
    KeyStroke[] strokes)
  {
    var destination = new char[word.Length];

    Assert.Equal(correction, LetterCaseCorrector.Correct(word, strokes, destination));
    Assert.Equal(expected, new string(destination));
  }

  private static void AssertUnchanged(string word, bool isCapsLockOn = false) =>
    AssertUnchanged(word, TypedKeys.Of(word, isCapsLockOn));

  private static void AssertUnchanged(string word, KeyStroke[] strokes)
  {
    var destination = new char[word.Length];

    Assert.Equal(None, LetterCaseCorrector.Correct(word, strokes, destination));
    Assert.All(destination, character => Assert.Equal('\0', character));
  }
}
