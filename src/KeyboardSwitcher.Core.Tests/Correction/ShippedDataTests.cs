using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Tests.Layouts;

namespace KeyboardSwitcher.Core.Tests.Correction;

/// <summary>The examples of the PRD with the data files of the application and the rules of a new installation.</summary>
public class ShippedDataTests(ShippedDataTests.ShippedData data) : IClassFixture<ShippedDataTests.ShippedData>
{
  // Acceptance criterion 1 of the PRD.
  [Theory]
  [InlineData("ghbdtn", "привет", Language.Russian)]
  [InlineData("руддщ", "hello", Language.English)]
  [Trait("Requirement", "FR-11")]
  public void Decide_ExampleInTheWrongLayout_IsCorrected(string typed, string expected, Language language)
  {
    var (decision, text) = Decide(typed);

    Assert.Equal(expected, text);
    Assert.Equal(language, decision.Language);
  }

  // Acceptance criterion 11 of the PRD.
  [Theory]
  [InlineData("МЫ", "VS")]
  [InlineData("VS", "VS")]
  [InlineData("мы", "мы")]
  [InlineData("Мы", "Мы")]
  [InlineData("МЫШЬ", "МЫШЬ")]
  [Trait("Requirement", "FR-52")]
  [Trait("Requirement", "FR-59")]
  public void Decide_DefaultRule_ReplacesOnlyTheWordInCapitals(string typed, string expected) =>
    Assert.Equal(expected, Decide(typed).Text);

  [Fact]
  [Trait("Requirement", "FR-57")]
  public void Decide_PhraseInRussianCapitals_Stays()
  {
    var first = Decide("ЭТО");
    var second = Decide("МЫ", first.Decision.Phrase);

    Assert.Equal("ЭТО МЫ", $"{first.Text} {second.Text}");
  }

  // Acceptance criterion 12 of the PRD.
  [Fact]
  [Trait("Requirement", "FR-22")]
  public void Decide_DoNotCorrectRule_KeepsTheTwoCapitals()
  {
    Assert.True(WordRule.TryCreate("AEneas", WordRuleAction.DoNotCorrect, out var rule, out _));
    Assert.True(WordRuleSet.TryCreate([rule], StandardLayouts.Both, out var rules, out _));

    Assert.Equal("Aeneas", Decide("AEneas").Text);
    Assert.Equal("AEneas", Decide("AEneas", rules: rules).Text);
  }

  [Theory]
  [InlineData("GJbob", "Поищи")]
  [InlineData("ПОищи", "Поищи")]
  [InlineData("ШУтгьукфиду", "ШУтгьукфиду")]
  [InlineData("ШВшызщыфиду", "ШВшызщыфиду")]
  [InlineData("IEnumerable", "IEnumerable")]
  [InlineData("IDisposable", "IDisposable")]
  [Trait("Requirement", "FR-21")]
  [Trait("Requirement", "FR-60")]
  public void Decide_LongShiftAfterADeletion_GivesOneCapitalOnlyToAKnownWord(string typed, string expected) =>
    Assert.Equal(expected, Decide(typed, mayBePart: true).Text);

  // Acceptance criterion 18 of the PRD.
  [Theory]
  [InlineData("IEnumerable")]
  [InlineData("IDisposable")]
  [InlineData("IQueryable")]
  [InlineData("ТАтоэба")]
  [InlineData("КРаминор")]
  [InlineData("KRaminor")]
  [Trait("Requirement", "FR-21")]
  [Trait("Requirement", "AL-4")]
  public void Decide_LongShiftInAnUnknownWord_Stays(string typed)
  {
    Assert.Equal(typed, Decide(typed).Text);
    Assert.Equal(typed, Decide(typed, new(Language.Russian)).Text);
  }

  // Forms of Russian words are known too. "AEneas" is a known limit: the name with one capital is in the word list.
  [Theory]
  [InlineData("ПРивет", "Привет")]
  [InlineData("ПРиветами", "Приветами")]
  [InlineData("\"ПРивет\",", "\"Привет\",")]
  [InlineData("HEllo", "Hello")]
  [InlineData("\"HEllo\",", "\"Hello\",")]
  [InlineData("GHbdtn", "Привет")]
  [InlineData("РУддщ", "Hello")]
  [InlineData("RHfvbyjh", "КРаминор")]
  [InlineData("ШУтгьукфиду", "IEnumerable")]
  [InlineData("ШВшызщыфиду", "IDisposable")]
  [InlineData("AEneas", "Aeneas")]
  [Trait("Requirement", "FR-21")]
  public void Decide_LongShift_GivesOneCapitalOnlyToAKnownWord(string typed, string expected) =>
    Assert.Equal(expected, Decide(typed).Text);

  [Theory]
  [InlineData("example.com")]
  [InlineData("site.ru")]
  [InlineData("ya.ru")]
  [InlineData("file.txt")]
  [InlineData("ntv2")]
  [InlineData("sha256")]
  [InlineData("v1.0.3")]
  [InlineData("camelCase")]
  [InlineData("DBContext")]
  [InlineData("GB")]
  [InlineData("KB")]
  [InlineData("DJ")]
  [InlineData("VTX")]
  [InlineData("CNJ")]
  [InlineData("ГОСТ")]
  [InlineData("МВД")]
  [InlineData("OAuth")]
  [InlineData("IPsec")]
  [InlineData("МГц")]
  [InlineData("MHz")]
  [InlineData("BSc")]
  [Trait("Requirement", "FR-17")]
  [Trait("Requirement", "FR-22")]
  public void Decide_CorrectTechnicalText_Stays(string typed)
  {
    Assert.Equal(typed, Decide(typed).Text);
    Assert.Equal(typed, Decide(typed, new(Language.Russian)).Text);
  }

  // The Russian readings of the first four are rare words. "zxc" and the next two are on no list.
  [Theory]
  [InlineData("btn")]
  [InlineData("cfg")]
  [InlineData("fn")]
  [InlineData("lbl")]
  [InlineData("zxc")]
  [InlineData("rng")]
  [InlineData("buf")]
  [InlineData("idx")]
  [InlineData("pkg")]
  [InlineData("systemctl")]
  [Trait("Requirement", "AL-4")]
  [Trait("Requirement", "FR-17")]
  public void Decide_Abbreviation_StaysWithAndWithoutARussianContext(string typed)
  {
    Assert.Equal(typed, Decide(typed).Text);
    Assert.Equal(typed, Decide(typed, new(Language.Russian)).Text);
  }

  // These words share their keys with abbreviations that the term list leaves out on purpose.
  [Theory]
  [InlineData("иду")]
  [InlineData("ты")]
  [InlineData("вид")]
  [InlineData("уме")]
  [InlineData("псы")]
  [InlineData("усы")]
  [InlineData("вузы")]
  [InlineData("ига")]
  [InlineData("озу")]
  [InlineData("тз")]
  [InlineData("кт")]
  [InlineData("шву")]
  [Trait("Requirement", "AL-4")]
  public void Decide_RussianWordOnTheKeysOfAnAbbreviation_Stays(string typed)
  {
    Assert.Equal(typed, Decide(typed).Text);
    Assert.Equal(typed, Decide(typed, new(Language.English)).Text);
  }

  [Theory]
  [InlineData("зкштеа", "printf")]
  [InlineData("швч", "idx")]
  [InlineData("ntv", "тем")]
  [InlineData("vtx", "меч")]
  [InlineData("dbl", "вид")]
  [Trait("Requirement", "AL-1")]
  public void Decide_ShortWordOrTermInTheWrongLayout_IsStillCorrected(string typed, string expected) =>
    Assert.Equal(expected, Decide(typed).Text);

  // The key of the Russian quotation mark types "@" in the English layout. It is a boundary and stays on the screen.
  [Theory]
  [InlineData("Lf", "Да", '\0')]
  [InlineData("Lf", "Да", '@')]
  [InlineData("Lf", "Да", '?')]
  [InlineData("Z", "Я", '\0')]
  [InlineData("Yt", "Не", '\0')]
  [InlineData("Ghbdtn", "Привет", '\0')]
  [Trait("Requirement", "FR-16")]
  [Trait("Requirement", "FR-17")]
  public void Decide_WordAfterARussianQuotationMark_IsCorrectedInARussianPhrase(string typed, string expected, char after) =>
    Assert.Equal(expected, Decide(typed, new(Language.Russian), new('@', after)).Text);

  [Theory]
  [InlineData("yt", '@', '\0', null, Language.Russian)]
  [InlineData("lf", '@', '\0', null, Language.Russian)]
  [InlineData("NS", '@', '\0', null, Language.Russian)]
  [InlineData("Vtx", '@', '\0', null, Language.Russian)]
  [InlineData("Lf", '@', '\0', null, null)]
  [InlineData("Lf", '@', '\0', null, Language.English)]
  [InlineData("Lf", '@', '\0', Language.English, Language.Russian)]
  [InlineData("Lf", '@', '_', null, Language.Russian)]
  [InlineData("Lf", '\0', '@', null, Language.Russian)]
  [InlineData("Lf", '#', '\0', null, Language.Russian)]
  [InlineData("Lf", '/', '\0', null, Language.Russian)]
  [InlineData("Lf", '\\', '\0', null, Language.Russian)]
  [InlineData("Lf", '&', '\0', null, Language.Russian)]
  [Trait("Requirement", "FR-17")]
  [Trait("Requirement", "AL-4")]
  public void Decide_NameTagAddressOrPath_StaysInARussianPhrase(
    string typed, char before, char after, Language? joined, Language? phrase) =>
    Assert.Equal(typed, Decide(typed, new(phrase), new(before, after, joined)).Text);

  // The English quotation mark is the key of "Э".
  [Theory]
  [InlineData("ЭШ", "\"I")]
  [InlineData("ЭФ", "\"A")]
  [InlineData("ЭФЭ", "\"A\"")]
  [Trait("Requirement", "FR-16")]
  [Trait("Requirement", "FR-17")]
  public void Decide_OneLetterWithAnEnglishQuotationMark_IsNoAbbreviation(string typed, string expected)
  {
    Assert.Equal(expected, Decide(typed, new(Language.English)).Text);
    Assert.Equal(typed, Decide(typed, new(Language.Russian)).Text);
  }

  [Theory]
  [InlineData("ЭВМ")]
  [InlineData("ФСЭ")]
  [InlineData("ЭМ")]
  [InlineData("ЭХ")]
  [Trait("Requirement", "FR-17")]
  public void Decide_RussianAbbreviationWithAQuotationMarkKey_Stays(string typed) =>
    Assert.Equal(typed, Decide(typed, new(Language.English)).Text);

  // In a usual sentence "ntv" is the Russian "тем".
  [Theory]
  [InlineData('/')]
  [InlineData('\\')]
  [InlineData('_')]
  [InlineData('@')]
  [Trait("Requirement", "FR-17")]
  public void Decide_PartOfAPathOrAnAddress_Stays(char before)
  {
    Assert.Equal("тем", Decide("ntv").Text);
    Assert.Equal("ntv", Decide("ntv", surroundings: new(before, JoinedLayout: Language.English)).Text);
  }

  [Theory]
  [InlineData("GHBDTN", "ПРИВЕТ")]
  [InlineData("RFR", "КАК")]
  [InlineData("ЕРУ", "THE")]
  [InlineData("РЕЕЗ", "HTTP")]
  [InlineData("ФЗШ", "API")]
  [InlineData("сфьудСфыу", "camelCase")]
  [InlineData("ЭРщцЭ", "\"How\"")]
  [InlineData("юТУЕ", ".NET")]
  [InlineData("ЭТо", "Это")]
  [InlineData("THe", "The")]
  [Trait("Requirement", "FR-17")]
  [Trait("Requirement", "FR-21")]
  public void Decide_WrongTextWithATechnicalShape_IsCorrected(string typed, string expected) =>
    Assert.Equal(expected, Decide(typed).Text);

  private (CorrectionDecision Decision, string Text) Decide(
    string typed, PhraseContext phrase = default, WordSurroundings surroundings = default, WordRuleSet? rules = null, bool mayBePart = false)
  {
    var text = typed.ToCharArray();
    var decision = data.Corrector.Decide(
      TypedKeys.Of(typed),
      StandardLayouts.Both,
      rules ?? data.DefaultRules,
      new(TypedKeys.LanguageOf(typed), phrase, Surroundings: surroundings, MayBePart: mayBePart, IsLayoutCorrected: mayBePart),
      text);

    return (decision, new string(text));
  }

  /// <summary>Reads the files once for all tests of the class.</summary>
  public sealed class ShippedData
  {
    public ShippedData()
    {
      Assert.True(WordRuleSet.TryCreate(WordRuleSet.DefaultRules, StandardLayouts.Both, out var rules, out _));
      DefaultRules = rules;
    }

    public WordCorrector Corrector { get; } =
      new(new LanguageDetector(ReadModel("ru", Language.Russian), ReadModel("en", Language.English)));

    public WordRuleSet DefaultRules { get; }

    private static LanguageModel ReadModel(string code, Language language)
    {
      var folder = Path.Combine(AppContext.BaseDirectory, "data");
      using var words = File.OpenRead(Path.Combine(folder, $"words.{code}.dat"));
      using var trigrams = File.OpenRead(Path.Combine(folder, $"trigrams.{code}.dat"));

      return LanguageModel.Read(words, trigrams, language);
    }
  }
}
