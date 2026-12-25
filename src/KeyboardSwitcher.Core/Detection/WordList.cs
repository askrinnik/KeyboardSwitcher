using System.Buffers.Binary;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Detection;

/// <summary>
/// The known words of one language in memory. Lookups allocate nothing and are exact, so an unknown word is never taken
/// for a known one.
/// </summary>
/// <remarks>
/// The words form a minimal acyclic graph: words share their beginnings and their endings. Payload of the file:
/// <code>
/// size  field
/// 4     number of words, w
/// 4     number of nodes, n
/// 4     number of edges, e
/// n     nodes: bit 7 means "a word ends here", bits 0 to 6 are the number of edges
/// e     letters of the edges, as indexes in the alphabet, ascending in each node
/// 4e    target nodes of the edges
/// w     WordInfo values of the words in alphabetical order
/// </code>
/// A target always comes before its source, so the graph has no cycles and the root is the last node.
/// </remarks>
public sealed class WordList
{
  internal const int HeaderSize = 12;
  internal const int EndOfWordFlag = 0x80;

  private readonly WordAlphabet _alphabet;
  private readonly Node[] _nodes;
  private readonly Edge[] _edges;
  private readonly byte[] _values;

  private WordList(WordAlphabet alphabet, Node[] nodes, Edge[] edges, byte[] values)
  {
    _alphabet = alphabet;
    _nodes = nodes;
    _edges = edges;
    _values = values;
  }

  /// <summary>The number of words.</summary>
  public int Count => _values.Length;

  /// <summary>Reads a file that <see cref="WordListWriter"/> wrote.</summary>
  /// <exception cref="LanguageDataException">The file is damaged, truncated, unsupported or not for the language.</exception>
  public static WordList Read(Stream stream, Language language)
  {
    var alphabet = WordAlphabet.Of(language);
    ReadOnlySpan<byte> payload = DataFile.Read(stream, DataFileKind.Words, language);
    if (payload.Length < HeaderSize)
    {
      throw DataFile.Damaged();
    }

    var wordCount = BinaryPrimitives.ReadInt32LittleEndian(payload);
    var nodeCount = BinaryPrimitives.ReadInt32LittleEndian(payload[4..]);
    var edgeCount = BinaryPrimitives.ReadInt32LittleEndian(payload[8..]);
    if (wordCount < 0 || nodeCount < 1 || edgeCount < 0
      || payload.Length != HeaderSize + (long)nodeCount + (5L * edgeCount) + wordCount)
    {
      throw DataFile.Damaged();
    }

    var nodeBytes = payload.Slice(HeaderSize, nodeCount);
    var letters = payload.Slice(HeaderSize + nodeCount, edgeCount);
    var targets = payload.Slice(HeaderSize + nodeCount + edgeCount, 4 * edgeCount);
    var nodes = new Node[nodeCount];
    var edges = new Edge[edgeCount];
    var wordsBelow = new int[nodeCount];
    var next = 0;
    for (var i = 0; i < nodeCount; i++)
    {
      var isEndOfWord = (nodeBytes[i] & EndOfWordFlag) != 0;
      var node = new Node(next, nodeBytes[i] & ~EndOfWordFlag, isEndOfWord);
      if (node.EdgeCount > edgeCount - next)
      {
        throw DataFile.Damaged();
      }

      long words = isEndOfWord ? 1 : 0;
      for (var previousLetter = -1; next < node.FirstEdge + node.EdgeCount; next++)
      {
        var letter = letters[next];
        var target = BinaryPrimitives.ReadInt32LittleEndian(targets[(4 * next)..]);
        if (letter <= previousLetter || letter >= alphabet.Count || target < 0 || target >= i)
        {
          throw DataFile.Damaged();
        }

        edges[next] = new Edge(target, (int)words, letter);
        words += wordsBelow[target];
        previousLetter = letter;

        // Checked at every step, so that the sum cannot overflow.
        if (words > wordCount)
        {
          throw DataFile.Damaged();
        }
      }

      // Only the root of an empty list may lead to no word. HasPrefix relies on this.
      if (words == 0 && nodeCount > 1)
      {
        throw DataFile.Damaged();
      }

      nodes[i] = node;
      wordsBelow[i] = (int)words;
    }

    return next == edgeCount && wordsBelow[^1] == wordCount
      ? new WordList(alphabet, nodes, edges, payload[^wordCount..].ToArray())
      : throw DataFile.Damaged();
  }

  /// <summary>Finds a word in any letter case. See <see cref="WordAlphabet"/> for the normalisation.</summary>
  /// <returns>False if the word is unknown.</returns>
  public bool TryGetWord(ReadOnlySpan<char> word, out WordInfo info)
  {
    if (TryFollow(word, out var node, out var index) && node.IsEndOfWord)
    {
      info = new WordInfo(_values[index]);
      return true;
    }

    info = default;
    return false;
  }

  /// <summary>Tells whether at least one word starts with these letters or is equal to them.</summary>
  public bool HasPrefix(ReadOnlySpan<char> prefix) => TryFollow(prefix, out _, out _) && Count > 0;

  private bool TryFollow(ReadOnlySpan<char> letters, out Node node, out int index)
  {
    node = _nodes[^1];
    index = 0;
    foreach (var character in letters)
    {
      var letter = _alphabet.IndexOf(character);
      var isFound = false;
      foreach (ref readonly var edge in _edges.AsSpan(node.FirstEdge, node.EdgeCount))
      {
        if (edge.Letter == letter)
        {
          index += edge.WordsBefore;
          node = _nodes[edge.Target];
          isFound = true;
          break;
        }
      }

      if (!isFound)
      {
        return false;
      }
    }

    return true;
  }

  private readonly record struct Node(int FirstEdge, int EdgeCount, bool IsEndOfWord);

  /// <param name="Target">The node that the edge leads to.</param>
  /// <param name="WordsBefore">Words of the source node that come before the words of this edge.</param>
  /// <param name="Letter">The index of the letter in the alphabet.</param>
  private readonly record struct Edge(int Target, int WordsBefore, byte Letter);
}
