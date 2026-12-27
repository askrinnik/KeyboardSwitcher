using System.Text;
using KeyboardSwitcher.DictionaryBuilder;

const int SampleSize = 6_000;
const int MaxPerAuthor = 120;

var dataFolder = "data";
var cacheFolder = Path.Combine(Path.GetTempPath(), "KeyboardSwitcher.DictionaryBuilder");
var (russianExport, englishExport) = ("", "");
var isForSounds = false;
var isForIcon = false;
for (var i = 0; i < args.Length;)
{
  switch (args.AsSpan(i))
  {
    case ["--data", var folder, ..]:
      dataFolder = folder;
      i += 2;
      break;

    case ["--cache", var folder, ..]:
      cacheFolder = folder;
      i += 2;
      break;

    case ["--samples", var russian, var english, ..]:
      (russianExport, englishExport) = (russian, english);
      i += 3;
      break;

    case ["--sounds", ..]:
      isForSounds = true;
      i++;
      break;

    case ["--icon", ..]:
      isForIcon = true;
      i++;
      break;

    default:
      Console.Error.WriteLine(
        """
        Usage: KeyboardSwitcher.DictionaryBuilder [--data <folder>] [--cache <folder>]
               KeyboardSwitcher.DictionaryBuilder --samples <Russian export> <English export> [--data <folder>]
               KeyboardSwitcher.DictionaryBuilder --sounds [--data <folder>]
               KeyboardSwitcher.DictionaryBuilder --icon [--data <folder>]
        """);
      return 1;
  }
}

Console.OutputEncoding = Encoding.UTF8;
if (isForSounds)
{
  var folder = Directory.CreateDirectory(Path.Combine(dataFolder, "sounds")).FullName;
  foreach (var (name, content) in SoundSynthesizer.CreateAll())
  {
    File.WriteAllBytes(Path.Combine(folder, name), content);
  }

  return 0;
}

if (isForIcon)
{
  var folder = Directory.CreateDirectory(Path.Combine(dataFolder, "icons")).FullName;
  File.WriteAllBytes(Path.Combine(folder, AppIcon.FileName), IconFile.Create(AppIcon.Sizes.Select(AppIcon.Draw)));
  return 0;
}

if (russianExport.Length > 0)
{
  string[] names = ["tuning", "final"];
  var sampler = new SentenceSampler(SampleSize, MaxPerAuthor);
  foreach (var (code, export) in new[] { ("ru", russianExport), ("en", englishExport) })
  {
    var samples = sampler.Draw(SentenceSampler.ReadExport(File.ReadLines(export)), names.Length);
    foreach (var (name, sample) in names.Zip(samples))
    {
      File.WriteAllLines(
        Path.Combine(dataFolder, $"sentences.{code}.{name}.tsv"),
        sample.Select(sentence => $"{sentence.Id}\t{sentence.Author}\t{sentence.Text}"));
    }
  }

  return 0;
}

using var client = new HttpClient();
await new DataBuilder(new SourceCache(cacheFolder, client.GetByteArrayAsync), dataFolder, Console.Out).BuildAsync(LanguageSources.All);

return 0;
