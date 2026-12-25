using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.DictionaryBuilder;

/// <summary>Estimates the probability of a letter after two other letters.</summary>
internal static class TrigramCounter
{
  // The weight of the shorter context. A combination that no word has gets a low probability, not zero.
  private const double Smoothing = 1;

  /// <summary>
  /// Counts the letters of all words. A word has the weight of its logarithmic frequency: the model is for words that
  /// the dictionary does not know, and with plain counts it would describe only the few most frequent words.
  /// </summary>
  /// <returns>Natural logarithms in the order that <see cref="TrigramModelWriter"/> needs.</returns>
  public static double[,,] Estimate(Language language, IEnumerable<KeyValuePair<string, WordInfo>> words)
  {
    var alphabet = WordAlphabet.Of(language);
    var symbols = alphabet.Count + 1;
    var counts = new double[symbols, symbols, symbols];
    foreach (var (word, info) in words)
    {
      // Abbreviations do not follow the spelling of the language.
      if (info.IsTechnicalTerm)
      {
        continue;
      }

      var weight = 1 + info.LogFrequency;
      var (first, second) = (0, 0);
      foreach (var character in word + TrigramModel.Boundary)
      {
        var third = alphabet.IndexOf(character) + 1;
        counts[first, second, third] += weight;
        (first, second) = (second, third);
      }
    }

    var pairs = new double[symbols, symbols];
    for (var a = 0; a < symbols; a++)
    {
      for (var b = 0; b < symbols; b++)
      {
        for (var c = 0; c < symbols; c++)
        {
          pairs[b, c] += counts[a, b, c];
        }
      }
    }

    var result = new double[symbols, symbols, symbols];
    for (var b = 0; b < symbols; b++)
    {
      var afterOne = Smooth(c => pairs[b, c], _ => 1.0 / symbols, symbols);
      for (var a = 0; a < symbols; a++)
      {
        var afterTwo = Smooth(c => counts[a, b, c], c => afterOne[c], symbols);
        for (var c = 0; c < symbols; c++)
        {
          result[a, b, c] = Math.Log(afterTwo[c]);
        }
      }
    }

    return result;
  }

  private static double[] Smooth(Func<int, double> count, Func<int, double> shorterContext, int symbols)
  {
    var total = Enumerable.Range(0, symbols).Sum(count);

    return [.. Enumerable.Range(0, symbols).Select(c => (count(c) + (Smoothing * shorterContext(c))) / (total + Smoothing))];
  }
}
