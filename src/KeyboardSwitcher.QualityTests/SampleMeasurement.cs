using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Tests.Layouts;

namespace KeyboardSwitcher.QualityTests;

/// <summary>The measurements of the sentences of one language in both modes of the detector.</summary>
internal sealed record SampleMeasurement(QualityMeasurement Normal, QualityMeasurement Careful)
{
  /// <summary>Measures a sample from <c>data/</c>.</summary>
  /// <param name="name">"tuning" or "final".</param>
  /// <param name="language">The language of the sentences.</param>
  /// <param name="options">The tuning of the detector.</param>
  public static SampleMeasurement Run(string name, Language language, DetectionOptions options)
  {
    var sentences = File.ReadLines(PathOf($"sentences.{CodeOf(language)}.{name}.tsv")).Select(GetText).ToList();
    var detector = new LanguageDetector(ReadModel(Language.Russian), ReadModel(Language.English), options);

    return new SampleMeasurement(Measure(DetectionStrictness.Normal), Measure(DetectionStrictness.Careful));

    QualityMeasurement Measure(DetectionStrictness strictness) => QualityMeasurement.Run(
      sentences,
      language,
      new TypingSimulator(
        StandardLayouts.Both,
        (word, situation) => detector.Decide(word, StandardLayouts.Both, situation),
        strictness));
  }

  private static string GetText(string line) => line.Split('\t') is [_, _, var text]
    ? text
    : throw new InvalidDataException("A line of a sample is not an id, an author and a text.");

  private static LanguageModel ReadModel(Language language)
  {
    using var words = File.OpenRead(PathOf($"words.{CodeOf(language)}.dat"));
    using var trigrams = File.OpenRead(PathOf($"trigrams.{CodeOf(language)}.dat"));

    return LanguageModel.Read(words, trigrams, language);
  }

  private static string CodeOf(Language language) => language == Language.Russian ? "ru" : "en";

  private static string PathOf(string name) => Path.Combine(AppContext.BaseDirectory, "data", name);
}
