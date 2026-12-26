using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Tests.Texts;

public sealed partial class InterfaceTextsTests
{
  /// <summary>The members of the class that are no texts.</summary>
  private static readonly string[] OtherMembers = [nameof(InterfaceTexts.Culture)];

  [Fact]
  [Trait("Requirement", "FR-81")]
  public void Resources_BothLanguages_HaveTheSameTextsAndPlaceholders()
  {
    var english = Read("");
    var russian = Read("ru");

    Assert.Equal(english.Keys.Order(), russian.Keys.Order());
    Assert.All(english.Concat(russian), text => Assert.False(string.IsNullOrWhiteSpace(text.Value), text.Key));
    Assert.All(english, text => Assert.Equal(FindPlaceholders(text.Value), FindPlaceholders(russian[text.Key])));
  }

  /// <summary>Otherwise a text would be missing at run time, or nothing would use it.</summary>
  [Fact]
  [Trait("Requirement", "FR-81")]
  public void Resources_Keys_AreTheMembersOfTheClass()
  {
    var members = typeof(InterfaceTexts)
      .GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
      .Where(member => member is PropertyInfo or MethodInfo { IsSpecialName: false })
      .Select(member => member.Name)
      .Except(OtherMembers);

    Assert.Equal(Read("").Keys.Order(), members.Order());
  }

  [Theory]
  [InlineData(InterfaceLanguage.Automatic, "ru-RU", "Выход")]
  [InlineData(InterfaceLanguage.Automatic, "en-GB", "Exit")]
  [InlineData(InterfaceLanguage.Automatic, "de-DE", "Exit")]
  [InlineData(InterfaceLanguage.Russian, "en-US", "Выход")]
  [InlineData(InterfaceLanguage.English, "ru-RU", "Exit")]
  [Trait("Requirement", "FR-81")]
  public void Choose_SettingAndWindows_GivesTheLanguage(InterfaceLanguage language, string windows, string expected) =>
    Assert.Equal(expected, InterfaceTexts.Choose(language, CultureInfo.GetCultureInfo(windows)).MenuExit);

  private static Dictionary<string, string> Read(string culture)
  {
    // Without the parents, so that a missing Russian text does not become the English one.
    var set = InterfaceTexts.Resources.GetResourceSet(
      CultureInfo.GetCultureInfo(culture), createIfNotExists: true, tryParents: false);
    Assert.NotNull(set);
    return set.Cast<DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);
  }

  private static string[] FindPlaceholders(string text) =>
    [.. Placeholder().Matches(text).Select(match => match.Value).Order()];

  [GeneratedRegex(@"\{[^}]*\}")]
  private static partial Regex Placeholder();
}
