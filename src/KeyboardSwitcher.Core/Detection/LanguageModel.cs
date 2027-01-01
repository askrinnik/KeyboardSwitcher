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

  /// <summary>The language that both parts belong to.</summary>
  public Language Language { get; }

  /// <summary>The known words.</summary>
  public WordList Words { get; }

  /// <summary>The model that rates words that are not in the list.</summary>
  public TrigramModel Trigrams { get; }

  /// <summary>Reads both data files of a language.</summary>
  /// <exception cref="LanguageDataException">A file is damaged, truncated, unsupported or not for the language.</exception>
  public static LanguageModel Read(Stream words, Stream trigrams, Language language) =>
    new(language, WordList.Read(words, language), TrigramModel.Read(trigrams, language));
}
