using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Tests.Layouts;

public class WorkingLayoutsTests
{
  private static readonly WorkingLayouts Layouts = StandardLayouts.Both;

  [Fact]
  [Trait("Requirement", "FR-3")]
  public void Indexer_EachLanguage_ReturnsItsLayoutAndTheOther()
  {
    Assert.Same(StandardLayouts.Russian, Layouts[Language.Russian]);
    Assert.Same(StandardLayouts.English, Layouts[Language.English]);
    Assert.Same(StandardLayouts.English, Layouts.OtherThan(Language.Russian));
    Assert.Same(StandardLayouts.Russian, Layouts.OtherThan(Language.English));
    Assert.Throws<ArgumentOutOfRangeException>(() => Layouts[(Language)2]);
  }

  [Theory]
  [InlineData("Ghbdtn? vbh", Language.English, "Привет, мир")]
  [InlineData("Руддщ цщкдв", Language.Russian, "Hello world")]
  [InlineData("j,]`v", Language.English, "объём")]
  [InlineData("МЫ", Language.Russian, "VS")]
  [InlineData("", Language.English, "")]
  [Trait("Requirement", "FR-12")]
  [Trait("Requirement", "FR-16")]
  public void Convert_KnownCharacters_ConvertsAndKeepsCase(string text, Language source, string expected)
  {
    var conversion = Layouts.Convert(text, source);

    Assert.Equal(expected, conversion.Text);
    Assert.True(conversion.IsComplete);
  }

  [Theory]
  [InlineData("gпh\n", Language.English, "ппр\n", new[] { 1, 3 })]
  [InlineData("ф₽", Language.Russian, "a₽", new[] { 1 })]
  [Trait("Requirement", "FR-4")]
  public void Convert_CharacterMissingInALayout_KeepsAndReportsIt(
    string text, Language source, string expected, int[] unconverted)
  {
    var conversion = Layouts.Convert(text, source);

    Assert.Equal(expected, conversion.Text);
    Assert.Equal(unconverted, conversion.UnconvertedPositions);
    Assert.False(conversion.IsComplete);
  }

  [Theory]
  [InlineData(",.;'[]`<>:\"{}~", Language.English, false)]
  [InlineData("/?!()-\\ ", Language.English, true)]
  [InlineData(".,!?:;\"-\\ ", Language.Russian, true)]
  [InlineData("бюжэхъё", Language.Russian, false)]
  [InlineData("aZ09+=", Language.English, false)]
  [Trait("Requirement", "FR-10")]
  [Trait("Requirement", "FR-16")]
  public void IsWordBoundary_CharacterOfActiveLayout_FollowsTheOtherLayout(
    string characters, Language active, bool expected) =>
    Assert.All(characters, character =>
    {
      Assert.True(Layouts[active].TryGetStroke(character, out var stroke));
      Assert.Equal(expected, Layouts.IsWordBoundary(stroke, active));
    });

  [Theory]
  [InlineData(Language.Russian)]
  [InlineData(Language.English)]
  [Trait("Requirement", "FR-10")]
  public void IsWordBoundary_KeyWithoutCharacter_ReturnsFalse(Language active) =>
    Assert.False(Layouts.IsWordBoundary(default, active));

  [Fact]
  [Trait("Requirement", "FR-4")]
  public void Convert_ChangedLayoutTable_UsesTheChangedKeys()
  {
    // A Russian variant with "ё" on the backslash key and a backslash on the key left of "1".
    var backslashKey = new PhysicalKey(0x2B);
    var graveKey = new PhysicalKey(0x29);
    var russian = new KeyboardLayout(
    [
      .. StandardLayouts.RussianMappings.Where(entry => entry.Key != backslashKey && entry.Key != graveKey),
      new(backslashKey, KeyModifiers.None, 'ё'),
      new(backslashKey, KeyModifiers.Shift, 'Ё'),
      new(graveKey, KeyModifiers.None, '\\'),
      new(graveKey, KeyModifiers.Shift, '/'),
    ]);
    var layouts = new WorkingLayouts(russian, StandardLayouts.English);

    Assert.Equal("ёлка", layouts.Convert(@"\krf", Language.English).Text);
    Assert.Equal("|krf", layouts.Convert("Ёлка", Language.Russian).Text);
    Assert.False(layouts.IsWordBoundary(new(backslashKey), Language.English));
    Assert.True(Layouts.IsWordBoundary(new(backslashKey), Language.English));
    Assert.Equal('Ё', russian.GetCharacter(new(backslashKey, KeyModifiers.CapsLock)));
  }

  [Fact]
  [Trait("Requirement", "SEC-2")]
  public void ToString_TextConversion_HidesTheText() =>
    Assert.Equal("TextConversion", Layouts.Convert("ghbdtn", Language.English).ToString());
}
