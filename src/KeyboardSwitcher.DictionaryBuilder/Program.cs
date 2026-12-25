using System.Text;
using KeyboardSwitcher.DictionaryBuilder;

var dataFolder = "data";
var cacheFolder = Path.Combine(Path.GetTempPath(), "KeyboardSwitcher.DictionaryBuilder");
for (var i = 0; i < args.Length; i += 2)
{
  switch (args.AsSpan(i))
  {
    case ["--data", var folder, ..]:
      dataFolder = folder;
      break;

    case ["--cache", var folder, ..]:
      cacheFolder = folder;
      break;

    default:
      Console.Error.WriteLine("Usage: KeyboardSwitcher.DictionaryBuilder [--data <folder>] [--cache <folder>]");
      return 1;
  }
}

Console.OutputEncoding = Encoding.UTF8;
using var client = new HttpClient();
await new DataBuilder(new SourceCache(cacheFolder, client.GetByteArrayAsync), dataFolder, Console.Out).BuildAsync(LanguageSources.All);

return 0;
