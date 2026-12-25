using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.QualityTests;

/// <summary>Reads the files of <c>data/</c>.</summary>
internal static class TestData
{
  /// <summary>Reads the word list and the trigrams of a language.</summary>
  public static LanguageModel ReadModel(Language language)
  {
    using var words = File.OpenRead(PathOf($"words.{CodeOf(language)}.dat"));
    using var trigrams = File.OpenRead(PathOf($"trigrams.{CodeOf(language)}.dat"));

    return LanguageModel.Read(words, trigrams, language);
  }

  /// <summary>Reads the sentences of a sample.</summary>
  /// <param name="part">"tuning" or "final".</param>
  /// <param name="language">The language of the sentences.</param>
  public static List<string> ReadSentences(string part, Language language) =>
    [.. ReadLines($"sentences.{CodeOf(language)}.{part}.tsv").Select(columns => columns[2])];

  /// <summary>Reads the technical text, grouped by its kind.</summary>
  /// <param name="part">"tuning" or "final".</param>
  public static ILookup<string, string> ReadTechnicalText(string part) =>
    ReadLines("technical-text.tsv")
      .Where(columns => columns[0] == part)
      .ToLookup(columns => columns[1], columns => columns[2]);

  private static IEnumerable<string[]> ReadLines(string name) => File
    .ReadLines(PathOf(name))
    .Select(line => line.Split('\t') is { Length: 3 } columns
      ? columns
      : throw new InvalidDataException($"A line of {name} does not have three columns."));

  private static string CodeOf(Language language) => language == Language.Russian ? "ru" : "en";

  private static string PathOf(string name) => Path.Combine(AppContext.BaseDirectory, "data", name);
}
