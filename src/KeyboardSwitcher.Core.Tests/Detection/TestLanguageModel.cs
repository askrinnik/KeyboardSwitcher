using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Tests.Detection;

/// <summary>Builds small language models. The scores of the words are easy to calculate by hand.</summary>
internal static class TestLanguageModel
{
  /// <summary>The logarithm for all three letters in a row that no word of the model has.</summary>
  public const double RareTrigram = -8;

  /// <summary>The logarithm for three letters in a row of a word. It is the typical value of the options.</summary>
  public const double UsualTrigram = -2.4375;

  /// <summary>Creates a model.</summary>
  /// <param name="language">The language.</param>
  /// <param name="words">The words with the logarithms of their frequencies.</param>
  /// <param name="terms">Technical terms without a frequency.</param>
  /// <param name="unknown">Words that look usual but are not in the dictionary.</param>
  public static LanguageModel Create(
    Language language,
    IReadOnlyDictionary<string, double> words,
    IReadOnlyList<string> terms,
    IReadOnlyList<string> unknown)
  {
    using var wordFile = new MemoryStream();
    using var trigramFile = new MemoryStream();
    WriteWords(wordFile, language, words, terms);
    TrigramModelWriter.Write(trigramFile, language, EstimateTrigrams(language, [.. words.Keys, .. unknown]));
    (wordFile.Position, trigramFile.Position) = (0, 0);

    return LanguageModel.Read(wordFile, trigramFile, language);
  }

  private static void WriteWords(
    Stream stream, Language language, IReadOnlyDictionary<string, double> words, IReadOnlyList<string> terms) =>
    WordListWriter.Write(
      stream,
      language,
      words
        .Select(word => KeyValuePair.Create(
          word.Key,
          WordInfo.Create(word.Value > 0 ? Math.Exp(word.Value) : 0, isTechnicalTerm: false)))
        .Concat(terms.Select(term => KeyValuePair.Create(term, WordInfo.Create(0, isTechnicalTerm: true)))));

  private static double[,,] EstimateTrigrams(Language language, IEnumerable<string> words)
  {
    var alphabet = WordAlphabet.Of(language);
    var symbols = alphabet.Count + 1;
    var table = new double[symbols, symbols, symbols];
    for (var i = 0; i < table.Length; i++)
    {
      table[i / symbols / symbols, i / symbols % symbols, i % symbols] = RareTrigram;
    }

    foreach (var word in words)
    {
      var (first, second) = (0, 0);
      foreach (var letter in word + TrigramModel.Boundary)
      {
        var third = alphabet.IndexOf(letter) + 1;
        table[first, second, third] = UsualTrigram;
        (first, second) = (second, third);
      }
    }

    return table;
  }
}
