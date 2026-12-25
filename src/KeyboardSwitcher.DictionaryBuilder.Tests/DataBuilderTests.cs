using System.Security.Cryptography;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.DictionaryBuilder.Tests;

public sealed class DataBuilderTests : IDisposable
{
  private readonly string _folder = Directory.CreateTempSubdirectory("KeyboardSwitcher.Tests").FullName;

  public void Dispose() => Directory.Delete(_folder, recursive: true);

  [Fact]
  [Trait("Requirement", "AL-7")]
  [Trait("Requirement", "AL-8")]
  public async Task BuildAsync_SameSources_WritesReadableFilesWithIdenticalBytes()
  {
    var sources = new[]
    {
      WriteSources(Language.Russian, "ru", ["SFX I Y 1", "SFX I а и ка"], ["1", "река/I"], ["река 5", "лол 3"], "фпв"),
      WriteSources(Language.English, "en", ["SFX S Y 1", "SFX S 0 s ."], ["1", "river/S"], ["river 5", "zoe 3"], "wpf"),
    };

    var first = await BuildAsync(sources);
    var second = await BuildAsync(sources);

    Assert.Equal(first, second);
    Assert.Equal(["hunspell-en.txt", "hunspell-ru.txt", "trigrams.en.dat", "trigrams.ru.dat", "words.en.dat", "words.ru.dat"], first.Keys);
    using var stream = File.OpenRead(Path.Combine(_folder, "words.ru.dat"));
    var words = WordList.Read(stream, Language.Russian);
    Assert.Equal(4, words.Count);
    Assert.All(["река", "реки", "лол", "фпв"], word => Assert.True(words.TryGetWord(word, out _)));
    Assert.Equal("notice\n", await File.ReadAllTextAsync(Path.Combine(_folder, "licenses", "hunspell-ru.txt"), TestContext.Current.CancellationToken));
  }

  private async Task<SortedDictionary<string, string>> BuildAsync(LanguageSources[] sources)
  {
    var cache = new SourceCache(CacheFolder, _ => throw new InvalidOperationException("Every source is in the cache."));
    await new DataBuilder(cache, _folder, TextWriter.Null).BuildAsync(sources);

    return new SortedDictionary<string, string>(
      Directory.EnumerateFiles(_folder, "*.dat").Concat(Directory.EnumerateFiles(Path.Combine(_folder, "licenses")))
        .ToDictionary(path => Path.GetFileName(path), path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))),
      StringComparer.Ordinal);
  }

  private string CacheFolder => Directory.CreateDirectory(Path.Combine(_folder, "cache")).FullName;

  private LanguageSources WriteSources(
    Language language, string code, string[] affixes, string[] words, string[] frequencies, string term)
  {
    File.WriteAllText(Path.Combine(_folder, $"technical-terms.{code}.txt"), term);

    return new(
      language,
      code,
      WriteSource($"{code}.aff", affixes),
      WriteSource($"{code}.dic", words),
      WriteSource($"hunspell-{code}.txt", ["notice"]),
      WriteSource($"frequency-{code}.txt", frequencies));
  }

  private SourceFile WriteSource(string name, string[] lines)
  {
    var path = Path.Combine(CacheFolder, name);
    File.WriteAllText(path, string.Join('\n', lines) + "\n");

    return new(name, new Uri("https://example.test/"), Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))));
  }
}
