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
    Assert.True(WordRule.TryCreate("DBase", WordRuleAction.DoNotCorrect, out var rule, out _));
    Assert.True(WordRuleSet.TryCreate([rule], StandardLayouts.Both, out var rules, out _));

    Assert.Equal("Dbase", Decide("DBase").Text);
    Assert.Equal("DBase", Decide("DBase", rules: rules).Text);
  }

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
    string typed, PhraseContext phrase = default, WordSurroundings surroundings = default, WordRuleSet? rules = null)
  {
    var text = typed.ToCharArray();
    var decision = data.Corrector.Decide(
      TypedKeys.Of(typed),
      StandardLayouts.Both,
      rules ?? data.DefaultRules,
      new(TypedKeys.LanguageOf(typed), phrase, Surroundings: surroundings),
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
