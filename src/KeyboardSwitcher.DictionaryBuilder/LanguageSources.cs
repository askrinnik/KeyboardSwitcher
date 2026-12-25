using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.DictionaryBuilder;

/// <summary>
/// The files that the data of one language is built from. See <c>data/README.md</c> for authors and licences.
/// </summary>
internal sealed record LanguageSources(
  Language Language,
  string Code,
  SourceFile Affixes,
  SourceFile Words,
  SourceFile Notice,
  SourceFile Frequencies)
{
  // This mirror has every Hunspell dictionary next to its own notice. The LibreOffice repository has the same word
  // lists, but its folder for English mixes the notices of several dictionaries, one of them the GPL.
  private const string Hunspell =
    "https://raw.githubusercontent.com/wooorm/dictionaries/836d7c2032167880e639a1fe522748733e528c2d/dictionaries";

  private const string FrequencyWords =
    "https://raw.githubusercontent.com/hermitdave/FrequencyWords/525f9b560de45753a5ea01069454e72e9aa541c6/content/2018";

  public static IReadOnlyList<LanguageSources> All { get; } =
  [
    new(
      Language.Russian,
      "ru",
      new("hunspell-ru.aff", new($"{Hunspell}/ru/index.aff"), "38CE7D4AF78E211E9BAFE4BF7E3D6A2C420591136CB738EC6648F8FDF6524CD7"),
      new("hunspell-ru.dic", new($"{Hunspell}/ru/index.dic"), "F6047416A0204ADBECF3A451B874EC8A97EE37E2CBC714466EF04D8DBCC0D6FC"),
      new("hunspell-ru.txt", new($"{Hunspell}/ru/license"), "262AF2F6AD70A61E5EE1332FF44FA8EE50EDCA819CF33207D8AD6BA6A0C9BE52"),
      new("frequency-ru.txt", new($"{FrequencyWords}/ru/ru_full.txt"), "32DFD94138AEA2667EC455DCC8512029E39BD4B8EA70B09410D569B69D511A30")),
    new(
      Language.English,
      "en",
      new("hunspell-en_US.aff", new($"{Hunspell}/en/index.aff"), "8AE1F19D4840D957728AD90555D5A8DFF6CC5C046279C95FF0C00FC0A0136C7B"),
      new("hunspell-en_US.dic", new($"{Hunspell}/en/index.dic"), "F0B1A234BD178BDD01875B2A392A9647F888B8FE879F79C52AAE62C2759B3647"),
      new("hunspell-en_US.txt", new($"{Hunspell}/en/license"), "2A7E8D8AE9E8FACC84818546AE2A8D83AEC5E9C80A675FF789ACD1C338B53B3D"),
      new("frequency-en.txt", new($"{FrequencyWords}/en/en_full.txt"), "7FEA67AB954E2C01DF6C608C9826E594CF36F8823B3243554F88245FB75DC506")),
  ];

  public IReadOnlyList<SourceFile> Files => [Affixes, Words, Notice, Frequencies];
}
