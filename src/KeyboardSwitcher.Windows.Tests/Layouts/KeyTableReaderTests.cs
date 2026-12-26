using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Tests.Layouts;
using KeyboardSwitcher.Windows.Layouts;

namespace KeyboardSwitcher.Windows.Tests.Layouts;

public class KeyTableReaderTests
{
  private readonly FakeLayoutSystem _system = new();

  [Fact]
  [Trait("Requirement", "FR-4")]
  public void TryRead_LayoutWithDeadKeyAndLigature_LeavesOnlyThemOut()
  {
    var keys = KeyTableReader.TryRead(_system, FakeLayoutSystem.German);

    Assert.NotNull(keys);
    Assert.Equal(KeyboardLayout.NoCharacter, keys.GetCharacter(new(FakeLayoutSystem.AcuteKey)));
    Assert.Equal(KeyboardLayout.NoCharacter, keys.GetCharacter(new(FakeLayoutSystem.LigatureKey)));

    var others = StandardLayouts.EnglishMappings
      .Where(entry => entry.Key != FakeLayoutSystem.AcuteKey && entry.Key != FakeLayoutSystem.LigatureKey);
    Assert.All(others, entry => Assert.Equal(entry.Character, keys.GetCharacter(new(entry.Key, entry.Modifiers))));
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  [Trait("Requirement", "FR-4")]
  public void TryRead_DeadKeyWaits_ReturnsNothing(bool isAccentCombined)
  {
    _system.IsDeadKeyWaiting = true;
    _system.IsAccentCombined = isAccentCombined;

    Assert.Null(KeyTableReader.TryRead(_system, FakeLayoutSystem.English));
  }

  [Fact]
  [Trait("Requirement", "FR-4")]
  public void TryRead_DeadKeyIsPressedMeanwhile_ReturnsNothing()
  {
    var calls = 0;
    _system.IsAccentCombined = true;
    _system.BeforeTranslate = () => _system.IsDeadKeyWaiting = ++calls > 100;

    Assert.Null(KeyTableReader.TryRead(_system, FakeLayoutSystem.English));
  }
}
