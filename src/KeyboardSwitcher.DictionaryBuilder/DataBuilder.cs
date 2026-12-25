using KeyboardSwitcher.Core.Detection;

namespace KeyboardSwitcher.DictionaryBuilder;

/// <summary>Builds the files of the data folder. Equal sources give equal bytes.</summary>
internal sealed class DataBuilder(SourceCache cache, string dataFolder, TextWriter output)
{
  private const string LicenceFolder = "licenses";

  // doc/dictionary-analysis.md measured the coverage with this limit.
  private const int FrequentRanks = 200_000;

  public async Task BuildAsync(IReadOnlyList<LanguageSources> languages)
  {
    Directory.CreateDirectory(Path.Combine(dataFolder, LicenceFolder));
    var inputs = await Task.WhenAll(languages.Select(LoadAsync));
    foreach (var input in inputs)
    {
      var other = inputs.Single(candidate => candidate != input);
      var (language, code) = (input.Sources.Language, input.Sources.Code);
      var words = WordMerger.Merge(input.Words, other.Words);
      var wordFile = Path.Combine(dataFolder, $"words.{code}.dat");
      await using (var stream = File.Create(wordFile))
      {
        WordListWriter.Write(stream, language, words);
      }

      var trigramFile = Path.Combine(dataFolder, $"trigrams.{code}.dat");
      await using (var stream = File.Create(trigramFile))
      {
        TrigramModelWriter.Write(stream, language, TrigramCounter.Estimate(language, words));
      }

      var inactiveTerms = input.Words.Terms.Where(term => !words.TryGetValue(term, out var info) || !info.IsTechnicalTerm);
      await output.WriteLineAsync(
        $"""
        {language}: {input.FormCount} dictionary forms, {input.Words.Dictionary.Count} after the normalisation
          {words.Count} words, {words.Values.Count(info => info.HasFrequency)} with a frequency, {new FileInfo(wordFile).Length} bytes
          {words.Values.Count(info => info.IsTechnicalTerm)} terms; not used because of a frequent word of the other language: {string.Join(' ', inactiveTerms)}
          {new FileInfo(trigramFile).Length} bytes of trigrams
        """);
    }
  }

  private async Task<Input> LoadAsync(LanguageSources sources)
  {
    var paths = await Task.WhenAll(sources.Files.Select(cache.GetAsync));
    var (affixes, dictionary, notice, frequencies) = (paths[0], paths[1], paths[2], paths[3]);

    // The licences ask for the unchanged notice next to the data.
    File.Copy(notice, Path.Combine(dataFolder, LicenceFolder, sources.Notice.Name), overwrite: true);

    var terms = TermList.Read(File.ReadLines(Path.Combine(dataFolder, $"technical-terms.{sources.Code}.txt")), sources.Language);
    var forms = new HunspellExpander(File.ReadLines(affixes))
      .Expand(File.ReadLines(dictionary))
      .Select(form => form.ToLowerInvariant())
      .ToHashSet();

    return new Input(
      sources,
      forms.Count,
      new LanguageWords(
        sources.Language,
        WordMerger.Normalize(forms, sources.Language),
        terms,
        new FrequencyList(File.ReadLines(frequencies), WordAlphabet.Of(sources.Language), FrequentRanks)));
  }

  private sealed record Input(LanguageSources Sources, int FormCount, LanguageWords Words);
}
