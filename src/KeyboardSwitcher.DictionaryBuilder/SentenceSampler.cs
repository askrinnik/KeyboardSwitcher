using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace KeyboardSwitcher.DictionaryBuilder;

/// <summary>
/// Draws the test sentences from a Tatoeba export. Equal exports give equal samples, and no sentence of one sample has
/// a near duplicate in another one.
/// </summary>
/// <param name="sampleSize">The number of sentences of a sample.</param>
/// <param name="maxPerAuthor">The highest number of sentences of one author in a sample.</param>
internal sealed class SentenceSampler(int sampleSize, int maxPerAuthor)
{
  // "Thank you, Tom" and "Thank you, Mary" are different enough: most short sentences share all words but one.
  private const int MinWordsOfNearDuplicate = 4;

  // The export writes a missing value like this.
  private const string NoValue = @"\N";

  /// <summary>Reads a "sentences_detailed" export. Sentences without an author are left out.</summary>
  /// <exception cref="InvalidDataException">A line has another format.</exception>
  public static IEnumerable<Sentence> ReadExport(IEnumerable<string> lines)
  {
    foreach (var line in lines)
    {
      if (line.Split('\t') is not [var id, _, var text, var author, _, _]
        || !int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
      {
        throw new InvalidDataException("A line of the export does not have the six columns of sentences_detailed.");
      }

      if (author is not ("" or NoValue))
      {
        yield return new Sentence(number, author, text);
      }
    }
  }

  /// <summary>Draws the samples one after the other in the order of the hashes of the ids.</summary>
  /// <exception cref="InvalidDataException">There are too few different sentences.</exception>
  public IReadOnlyList<IReadOnlyList<Sentence>> Draw(IEnumerable<Sentence> sentences, int sampleCount)
  {
    var samples = new List<IReadOnlyList<Sentence>>();
    var sample = new List<Sentence>();
    var authors = new Dictionary<string, int>();
    var usedPatterns = new HashSet<string>();
    foreach (var sentence in sentences.OrderBy(sentence => GetOrder(sentence.Id)).ThenBy(sentence => sentence.Id))
    {
      if (samples.Count == sampleCount)
      {
        break;
      }

      var count = authors.GetValueOrDefault(sentence.Author);
      var patterns = GetPatterns(sentence.Text);
      if (count == maxPerAuthor || patterns.Count == 0 || patterns.Any(usedPatterns.Contains))
      {
        continue;
      }

      authors[sentence.Author] = count + 1;
      usedPatterns.UnionWith(patterns);
      sample.Add(sentence);
      if (sample.Count == sampleSize)
      {
        samples.Add(sample);
        sample = [];
        authors.Clear();
      }
    }

    return samples.Count == sampleCount
      ? samples
      : throw new InvalidDataException("The export has too few different sentences for the samples.");
  }

  // The ids grow with time and follow the authors, so neither their order nor every n-th one would be a fair sample.
  private static ulong GetOrder(int id) =>
    BinaryPrimitives.ReadUInt64BigEndian(SHA256.HashData(Encoding.ASCII.GetBytes(id.ToString(CultureInfo.InvariantCulture))));

  /// <summary>
  /// Two sentences share a pattern if they have the same words, or if only one word at the same place differs. Case and
  /// marks do not count.
  /// </summary>
  private static List<string> GetPatterns(string text)
  {
    var letters = text.Select(character => char.IsLetterOrDigit(character) ? char.ToLowerInvariant(character) : ' ');
    var words = string.Concat(letters).Split(' ', StringSplitOptions.RemoveEmptyEntries);
    if (!text.Any(char.IsLetter))
    {
      return [];
    }

    List<string> patterns = [string.Join(' ', words)];
    if (words.Length >= MinWordsOfNearDuplicate)
    {
      patterns.AddRange(words.Select((_, index) => string.Join(' ', words.Select((word, i) => i == index ? "*" : word))));
    }

    return patterns;
  }
}
