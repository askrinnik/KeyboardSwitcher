using System.Text;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.DictionaryBuilder;

/// <summary>
/// Decides which words are known. Dictionary forms always are. Entries of the frequency list and our own terms are
/// weaker evidence, so they are left out when they would compete with a better known word of the other language.
/// </summary>
internal static class WordMerger
{
  // Shorter unknown entries are mostly abbreviations, syllables and fragments, and they often share their keys with
  // the most frequent short words of the other language.
  private const int MinFrequentLength = 3;

  // One use per million words.
  private const double FrequentUsesPerBillion = 1000;

  // The English dictionary has every letter as a word, because it has their names. In text only these are words.
  private const string EnglishSingleLetterWords = "ai";

  private static readonly Encoding Windows1251 = CodePagesEncodingProvider.Instance.GetEncoding(1251)!;
  private static readonly Encoding Koi8 = CodePagesEncodingProvider.Instance.GetEncoding("koi8-r")!;

  /// <summary>Normalises the forms of a dictionary and drops those that are not words, for example "1st".</summary>
  public static HashSet<string> Normalize(IEnumerable<string> forms, Language language)
  {
    var alphabet = WordAlphabet.Of(language);
    var words = new HashSet<string>();
    foreach (var form in forms)
    {
      if (alphabet.TryNormalize(form, out var word)
        && (word.Length > 1 || language != Language.English || EnglishSingleLetterWords.Contains(word, StringComparison.Ordinal)))
      {
        words.Add(word);
      }
    }

    return words;
  }

  /// <summary>Builds the word list of a language.</summary>
  /// <param name="own">The language.</param>
  /// <param name="other">The other language, whose words are typed with the same keys.</param>
  public static SortedDictionary<string, WordInfo> Merge(LanguageWords own, LanguageWords other)
  {
    var terms = own.Terms.Where(term => !HasBetterKnownTwin(term, own, other)).ToHashSet();
    var frequent = own.Frequencies.Frequent.Where(word =>
      word.Length >= MinFrequentLength
      && !word.Contains('\'', StringComparison.Ordinal)
      && !(KeyTwin.Of(word, own.Language) is { } twin && (other.Dictionary.Contains(twin) || other.Terms.Contains(twin)))
      && !IsWrongEncoding(word, own));

    var result = new SortedDictionary<string, WordInfo>(StringComparer.Ordinal);
    foreach (var word in own.Dictionary.Concat(terms).Concat(frequent))
    {
      result[word] = WordInfo.Create(own.Frequencies.GetUsesPerBillion(word), terms.Contains(word));
    }

    return result;
  }

  // A term may win against a rare word like "зги", which shares its keys with "pub", but not against "меч" ("vtx").
  private static bool HasBetterKnownTwin(string term, LanguageWords own, LanguageWords other) =>
    KeyTwin.Of(term, own.Language) is { } twin
    && other.Dictionary.Contains(twin)
    && other.Frequencies.GetUsesPerBillion(twin)
      >= Math.Max(FrequentUsesPerBillion, own.Frequencies.GetUsesPerBillion(term));

  // Some Russian subtitles were read as KOI8-R instead of Windows-1251, which made "врн" out of "что".
  private static bool IsWrongEncoding(string word, LanguageWords words) =>
    words.Language == Language.Russian
    && WordAlphabet.Of(words.Language).TryNormalize(Windows1251.GetString(Koi8.GetBytes(word.ToUpperInvariant())), out var original)
    && words.Dictionary.Contains(original);
}
