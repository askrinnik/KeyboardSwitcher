using System.Globalization;
using KeyboardSwitcher.Core.Detection;

namespace KeyboardSwitcher.DictionaryBuilder;

/// <summary>Counts of the words of a FrequencyWords list after the normalisation.</summary>
internal sealed class FrequencyList
{
  private readonly Dictionary<string, long> _counts = [];
  private readonly HashSet<string> _frequent = [];

  /// <summary>Reads the lines "word count", the most frequent word first.</summary>
  /// <param name="lines">The lines of the list.</param>
  /// <param name="alphabet">The alphabet of the language. Entries with other characters only add to the total.</param>
  /// <param name="frequentRanks">The number of lines from the start that count as frequent.</param>
  /// <exception cref="InvalidDataException">A line has another format.</exception>
  public FrequencyList(IEnumerable<string> lines, WordAlphabet alphabet, int frequentRanks)
  {
    var rank = 0;
    foreach (var line in lines)
    {
      rank++;
      var space = line.LastIndexOf(' ');
      if (space < 1 || !long.TryParse(line.AsSpan(space + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var count))
      {
        throw new InvalidDataException($"Line {rank} of the frequency list has no word and count.");
      }

      Total += count;
      if (alphabet.TryNormalize(line[..space], out var word))
      {
        _counts[word] = _counts.GetValueOrDefault(word) + count;
        if (rank <= frequentRanks)
        {
          _frequent.Add(word);
        }
      }
    }
  }

  /// <summary>The number of uses of all entries, also of those that are not words of the language.</summary>
  public long Total { get; }

  /// <summary>The words that were frequent.</summary>
  public IReadOnlyCollection<string> Frequent => _frequent;

  /// <summary>Returns the uses per billion words, or zero.</summary>
  public double GetUsesPerBillion(string word) => CountOf(word) * 1e9 / Total;

  // The list splits "don't" into "don" and "'t". The rarer part is an upper limit for the whole word, and the exact
  // count for "didn't". Without it the most common English contractions would look like words that nobody uses.
  private long CountOf(string word)
  {
    var apostrophe = word.IndexOf('\'', StringComparison.Ordinal);
    return apostrophe > 0 && !_counts.ContainsKey(word)
      ? Math.Min(_counts.GetValueOrDefault(word[..apostrophe]), _counts.GetValueOrDefault(word[apostrophe..]))
      : _counts.GetValueOrDefault(word);
  }
}
