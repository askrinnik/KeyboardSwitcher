using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.DictionaryBuilder;

/// <summary>Finds the word that the same keys type in the standard layout of the other language.</summary>
internal static class KeyTwin
{
  private const string EnglishKeys = "qwertyuiopasdfghjkl'zxcvbnm";
  private const string RussianKeys = "йцукенгшщзфывапролдэячсмить";

  /// <summary>Returns the other reading of a normalised word, or null if it has a character that is not a letter.</summary>
  public static string? Of(string word, Language language)
  {
    var (from, to) = language == Language.English ? (EnglishKeys, RussianKeys) : (RussianKeys, EnglishKeys);

    return word.All(from.Contains) ? string.Concat(word.Select(letter => to[from.IndexOf(letter, StringComparison.Ordinal)])) : null;
  }
}
