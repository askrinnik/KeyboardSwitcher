using System.Buffers.Binary;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Detection;

/// <summary>Writes the file that <see cref="WordList"/> reads. The order of the input does not matter.</summary>
public static class WordListWriter
{
  /// <summary>Writes the words of a language.</summary>
  /// <exception cref="ArgumentException">
  /// A word is empty, has a character outside the alphabet, or is there twice after the normalisation.
  /// </exception>
  public static void Write(Stream stream, Language language, IEnumerable<KeyValuePair<string, WordInfo>> words)
  {
    ArgumentNullException.ThrowIfNull(stream);
    ArgumentNullException.ThrowIfNull(words);

    var alphabet = WordAlphabet.Of(language);

    // The letters of an alphabet are in ordinal order, so this is also the order of the edges.
    var entries = words
      .Select(entry => (
        Word: alphabet.TryNormalize(entry.Key, out var word)
          ? word
          : throw new ArgumentException("A word has no letters or a character outside the alphabet.", nameof(words)),
        entry.Value))
      .OrderBy(entry => entry.Word, StringComparer.Ordinal)
      .ToArray();

    var graph = new GraphBuilder(alphabet);
    foreach (var (word, _) in entries)
    {
      graph.Add(word);
    }

    DataFile.Write(stream, DataFileKind.Words, language, graph.BuildPayload([.. entries.Select(entry => entry.Value.Value)]));
  }

  /// <summary>Builds the minimal graph from sorted words: a node is kept only if no equal node exists.</summary>
  private sealed class GraphBuilder(WordAlphabet alphabet)
  {
    private readonly Dictionary<string, int> _nodeIds = [];
    private readonly List<byte> _nodes = [];
    private readonly List<byte> _letters = [];
    private readonly List<int> _targets = [];

    // The nodes on the path of the last word. Later words can still add edges to them.
    private readonly List<OpenNode> _path = [new()];
    private string _lastWord = "";

    public void Add(string word)
    {
      var common = word.AsSpan().CommonPrefixLength(_lastWord);
      if (common == word.Length)
      {
        throw new ArgumentException("A word is there twice.", nameof(word));
      }

      CloseNodesBelow(common);
      for (var i = common; i < word.Length; i++)
      {
        _path.Add(new OpenNode());
      }

      _path[^1].IsEndOfWord = true;
      _lastWord = word;
    }

    public byte[] BuildPayload(byte[] values)
    {
      CloseNodesBelow(0);
      _ = Close(_path[0]);

      var payload = new byte[WordList.HeaderSize + _nodes.Count + (5 * _letters.Count) + values.Length];
      BinaryPrimitives.WriteInt32LittleEndian(payload, values.Length);
      BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(4), _nodes.Count);
      BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(8), _letters.Count);
      var position = WordList.HeaderSize;
      _nodes.CopyTo(payload, position);
      position += _nodes.Count;
      _letters.CopyTo(payload, position);
      position += _letters.Count;
      foreach (var target in _targets)
      {
        BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(position), target);
        position += 4;
      }

      values.CopyTo(payload, position);
      return payload;
    }

    private void CloseNodesBelow(int depth)
    {
      for (var i = _path.Count - 1; i > depth; i--)
      {
        var target = Close(_path[i]);
        _path.RemoveAt(i);
        _path[i - 1].Edges.Add(((byte)alphabet.IndexOf(_lastWord[i - 1]), target));
      }
    }

    private int Close(OpenNode node)
    {
      // A string is the simplest key with equality by content.
      var key = string.Join(',', node.Edges.Select(edge => $"{edge.Letter}:{edge.Target}").Prepend(node.IsEndOfWord ? "1" : "0"));
      if (_nodeIds.TryGetValue(key, out var id))
      {
        return id;
      }

      id = _nodes.Count;
      _nodeIds.Add(key, id);
      _nodes.Add((byte)(node.Edges.Count | (node.IsEndOfWord ? WordList.EndOfWordFlag : 0)));
      foreach (var (letter, target) in node.Edges)
      {
        _letters.Add(letter);
        _targets.Add(target);
      }

      return id;
    }

    private sealed class OpenNode
    {
      public List<(byte Letter, int Target)> Edges { get; } = [];

      public bool IsEndOfWord { get; set; }
    }
  }
}
