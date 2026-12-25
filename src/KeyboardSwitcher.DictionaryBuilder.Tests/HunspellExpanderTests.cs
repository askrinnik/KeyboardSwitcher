namespace KeyboardSwitcher.DictionaryBuilder.Tests;

public class HunspellExpanderTests
{
  private static readonly string[] EnglishAffixes =
  [
    "SET UTF-8",
    "TRY abc",
    "ONLYINCOMPOUND c",
    "PFX U Y 1",
    "PFX U   0     un         .",
    "SFX D Y 4",
    "SFX D   0     d          e",
    "SFX D   y     ied        [^aeiou]y",
    "SFX D   0     ed         [^ey]",
    "SFX D   0     ed         [aeiou]y",
    "SFX V N 1",
    "SFX V   e     ive        e",
    "",
    "# a comment",
  ];

  private static readonly string[] RussianAffixes =
  [
    "SFX I Y 3",
    "SFX I   а   ы     [^гк]а",
    "SFX I   а   и     [гк]а",
    "SFX I   а   у     а",
  ];

  [Theory]
  [InlineData("walk/D", "walk walked")]
  [InlineData("bake/D", "bake baked")]
  [InlineData("carry/D", "carried carry")]
  [InlineData("play/D", "play played")]
  [InlineData("play", "play")]
  [Trait("Requirement", "AL-1")]
  public void Expand_SuffixConditions_UsesTheMatchingRule(string line, string expected) =>
    Assert.Equal(expected, Expand(EnglishAffixes, line));

  [Theory]
  [InlineData("рука/I", "рука руки руку")]
  [InlineData("вода/I", "вода воду воды")]
  [Trait("Requirement", "AL-1")]
  public void Expand_RussianWord_GivesAllForms(string line, string expected) =>
    Assert.Equal(expected, Expand(RussianAffixes, line));

  [Fact]
  [Trait("Requirement", "AL-1")]
  public void Expand_PrefixAndSuffix_CombinesOnlyIfBothAllowIt() =>
    Assert.Equal("active actived create creative unactive unactived uncreate", Expand(EnglishAffixes, "active/UD", "create/UV"));

  [Fact]
  [Trait("Requirement", "AL-1")]
  public void Expand_FlagsWithoutForms_AreHandled() =>
    Assert.Equal("taboo", Expand(EnglishAffixes, "taboo/!", "1th/tc", ""));

  [Theory]
  [InlineData("FLAG long")]
  [InlineData("NEEDAFFIX x")]
  [InlineData("SET KOI8-R")]
  [InlineData("SFX A 0 s .")]
  [Trait("Requirement", "AL-7")]
  public void Constructor_UnsupportedOption_Throws(string line) =>
    Assert.Throws<InvalidDataException>(() => new HunspellExpander([line]));

  [Fact]
  [Trait("Requirement", "AL-7")]
  public void Constructor_AffixWithFlags_Throws() =>
    Assert.Throws<InvalidDataException>(() => new HunspellExpander(["SFX A Y 1", "SFX A 0 s/B ."]));

  [Fact]
  [Trait("Requirement", "AL-7")]
  public void Expand_FieldAfterTheFlags_Throws() =>
    Assert.Throws<InvalidDataException>(() => Expand(EnglishAffixes, "walk/D st:walk"));

  private static string Expand(string[] affixes, params string[] lines) =>
    string.Join(' ', new HunspellExpander(affixes).Expand(["1", .. lines]).Distinct().Order(StringComparer.Ordinal));
}
