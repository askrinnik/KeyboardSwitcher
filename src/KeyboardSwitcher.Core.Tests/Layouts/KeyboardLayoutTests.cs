using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Tests.Layouts;

public class KeyboardLayoutTests
{
  private static readonly PhysicalKey KeyA = new(0x1E);
  private static readonly PhysicalKey KeySemicolon = new(0x27);

  [Theory]
  [InlineData("ghbdtn", "привет")]
  [InlineData("Ghbdtn", "Привет")]
  [InlineData("GhBdTn", "ПрИвЕт")]
  [InlineData(",.;'[]`", "бюжэхъё")]
  [InlineData("<>:\"{}~", "БЮЖЭХЪЁ")]
  [Trait("Requirement", "FR-5")]
  [Trait("Requirement", "FR-12")]
  [Trait("Requirement", "FR-16")]
  public void Read_SameStrokes_GivesBothReadings(string english, string russian)
  {
    var strokes = StrokesOf(english);

    Assert.Equal(english, ReadAll(StandardLayouts.English, strokes));
    Assert.Equal(russian, ReadAll(StandardLayouts.Russian, strokes));
  }

  [Theory]
  [InlineData(KeyModifiers.None, 'a', 'ф', ';', 'ж')]
  [InlineData(KeyModifiers.Shift, 'A', 'Ф', ':', 'Ж')]
  [InlineData(KeyModifiers.CapsLock, 'A', 'Ф', ';', 'Ж')]
  [InlineData(KeyModifiers.CapsLock | KeyModifiers.Shift, 'a', 'ф', ':', 'ж')]
  [Trait("Requirement", "FR-12")]
  [Trait("Requirement", "FR-16")]
  public void GetCharacter_ShiftAndCapsLock_CapsLockActsOnLettersOnly(
    KeyModifiers modifiers, char englishA, char russianA, char englishSemicolon, char russianSemicolon)
  {
    Assert.Equal(englishA, StandardLayouts.English.GetCharacter(new(KeyA, modifiers)));
    Assert.Equal(russianA, StandardLayouts.Russian.GetCharacter(new(KeyA, modifiers)));
    Assert.Equal(englishSemicolon, StandardLayouts.English.GetCharacter(new(KeySemicolon, modifiers)));
    Assert.Equal(russianSemicolon, StandardLayouts.Russian.GetCharacter(new(KeySemicolon, modifiers)));
  }

  [Fact]
  [Trait("Requirement", "FR-4")]
  public void GetCharacter_AltGr_ReadsOwnLevel()
  {
    var stroke = new KeyStroke(new(0x09), KeyModifiers.AltGr);

    Assert.Equal('₽', StandardLayouts.Russian.GetCharacter(stroke));
    Assert.Equal(KeyboardLayout.NoCharacter, StandardLayouts.English.GetCharacter(stroke));
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  public void HasAltGr_OnlyALayoutWithSuchCharacters_IsTrue()
  {
    Assert.True(StandardLayouts.Russian.HasAltGr);
    Assert.False(StandardLayouts.English.HasAltGr);
  }

  [Theory]
  [InlineData(0x00, false)]
  [InlineData(0x3B, false)]
  [InlineData(0x1E, true)]
  [InlineData(0xFF, true)]
  [Trait("Requirement", "FR-4")]
  public void GetCharacter_KeyWithoutMapping_ReturnsNoCharacter(byte scanCode, bool isExtended)
  {
    var stroke = new KeyStroke(new(scanCode, isExtended));

    Assert.Equal(KeyboardLayout.NoCharacter, StandardLayouts.English.GetCharacter(stroke));
    Assert.False(StandardLayouts.English.IsLetter(stroke));
  }

  [Fact]
  [Trait("Requirement", "FR-4")]
  public void Read_KeyWithoutCharacter_ReturnsFalseAndKeepsPositions()
  {
    KeyStroke[] strokes = [new(KeyA), default, new(KeyA, KeyModifiers.Shift)];
    var result = new char[3];

    Assert.False(StandardLayouts.English.Read(strokes, result));
    Assert.Equal(['a', KeyboardLayout.NoCharacter, 'A'], result);
  }

  [Fact]
  [Trait("Requirement", "FR-4")]
  public void Read_ShortDestination_Throws() =>
    Assert.Throws<ArgumentException>(() => StandardLayouts.English.Read([new(KeyA)], []));

  [Fact]
  [Trait("Requirement", "NFR-1")]
  public void Read_CallerSuppliedSpans_DoesNotAllocate()
  {
    var strokes = StrokesOf("ghbdtn");
    var result = new char[strokes.Length];

    Allocations.AssertNone(() => StandardLayouts.Russian.Read(strokes, result));
  }

  [Theory]
  [InlineData('.', 0x34, KeyModifiers.None)]
  [InlineData('/', 0x35, KeyModifiers.None)]
  [InlineData('*', 0x09, KeyModifiers.Shift)]
  [InlineData('\\', 0x2B, KeyModifiers.None)]
  [InlineData(' ', 0x39, KeyModifiers.None)]
  [Trait("Requirement", "FR-4")]
  public void TryGetStroke_CharacterOnSeveralKeys_PrefersMainBlockThenFewerModifiers(
    char character, byte scanCode, KeyModifiers modifiers)
  {
    Assert.True(StandardLayouts.English.TryGetStroke(character, out var stroke));
    Assert.Equal(new(new(scanCode), modifiers), stroke);
  }

  [Fact]
  [Trait("Requirement", "FR-4")]
  public void TryGetStrokes_UnknownCharacter_ReturnsFalseAndKeepsPositions()
  {
    var strokes = new KeyStroke[3];

    Assert.False(StandardLayouts.English.TryGetStrokes("aжA", strokes));
    Assert.Equal([new(KeyA), default, new(KeyA, KeyModifiers.Shift)], strokes);
  }

  [Fact]
  [Trait("Requirement", "FR-4")]
  public void TryGetStrokes_ShortDestination_Throws() =>
    Assert.Throws<ArgumentException>(() => StandardLayouts.English.TryGetStrokes("a", []));

  [Theory]
  [InlineData(0x00, KeyModifiers.None, 'a')]
  [InlineData(0x80, KeyModifiers.None, 'a')]
  [InlineData(0x1E, KeyModifiers.CapsLock, 'a')]
  [InlineData(0x1E, KeyModifiers.None, '\0')]
  [InlineData(0x1E, KeyModifiers.None, '\r')]
  [InlineData(0x1E, KeyModifiers.None, '\uD83D')]
  [Trait("Requirement", "FR-4")]
  public void Constructor_InvalidMapping_Throws(byte scanCode, KeyModifiers modifiers, char character) =>
    Assert.Throws<ArgumentException>(() => new KeyboardLayout([new(new(scanCode), modifiers, character)]));

  [Fact]
  [Trait("Requirement", "FR-4")]
  public void Constructor_RepeatedKey_Throws() =>
    Assert.Throws<ArgumentException>(
      () => new KeyboardLayout([new(KeyA, KeyModifiers.None, 'a'), new(KeyA, KeyModifiers.None, 'b')]));

  [Fact]
  [Trait("Requirement", "SEC-2")]
  public void ToString_KeyTypes_HideTheKey()
  {
    var key = new PhysicalKey(0x1E);

    Assert.Equal("PhysicalKey", key.ToString());
    Assert.Equal("KeyStroke", new KeyStroke(key, KeyModifiers.Shift).ToString());
  }

  private static KeyStroke[] StrokesOf(string english)
  {
    var strokes = new KeyStroke[english.Length];
    Assert.True(StandardLayouts.English.TryGetStrokes(english, strokes));

    return strokes;
  }

  private static string ReadAll(KeyboardLayout layout, KeyStroke[] strokes)
  {
    var result = new char[strokes.Length];
    Assert.True(layout.Read(strokes, result));

    return new string(result);
  }
}
