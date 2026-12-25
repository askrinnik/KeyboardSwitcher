using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Detection;

/// <summary>The known words and the trigram model of one language.</summary>
public sealed class LanguageModel
{
  private LanguageModel(Language language, WordList words, TrigramModel trigrams)
  {
    Language = language;
    Words = words;
    Trigrams = trigrams;
  }

  public Language Language { get; }

  public WordList Words { get; }

  public TrigramModel Trigrams { get; }

  /// <summary>Reads both data files of a language.</summary>
  /// <exception cref="LanguageDataException">A file is damaged, truncated, unsupported or not for the language.</exception>
  public static LanguageModel Read(Stream words, Stream trigrams, Language language) =>
    new(language, WordList.Read(words, language), TrigramModel.Read(trigrams, language));
}
