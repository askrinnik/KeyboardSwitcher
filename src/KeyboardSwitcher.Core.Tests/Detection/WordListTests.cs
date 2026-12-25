using System.Buffers.Binary;
using System.Security.Cryptography;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Tests.Detection;

public class WordListTests
{
  private const int FileHeaderSize = 12;

  private static readonly string[] Words = ["рука", "руки", "руку", "река", "реки", "реку", "я", "рук", "ёлка"];

  [Fact]
  [Trait("Requirement", "AL-1")]
  public void TryGetWord_EveryWrittenWord_ReturnsItsOwnValue()
  {
    var words = Read(Write(Words));

    Assert.Equal(Words.Length, words.Count);
    for (var i = 0; i < Words.Length; i++)
    {
      Assert.True(words.TryGetWord(Words[i], out var info));
      Assert.Equal(i + 1, info.Value);
    }
  }

  [Theory]
  [InlineData("РУКА", true)]
  [InlineData("Елка", true)]
  [InlineData("ру", false)]
  [InlineData("рукав", false)]
  [InlineData("ре-ка", false)]
  [InlineData("hand", false)]
  [InlineData("", false)]
  [Trait("Requirement", "AL-1")]
  public void TryGetWord_AnyText_FindsWholeWordsInAnyCase(string text, bool expected) =>
    Assert.Equal(expected, Read(Write(Words)).TryGetWord(text, out _));

  [Theory]
  [InlineData("рук", true)]
  [InlineData("РУКА", true)]
  [InlineData("ёлк", true)]
  [InlineData("рукав", false)]
  [InlineData("рюк", false)]
  [InlineData("her", false)]
  [Trait("Requirement", "FR-10")]
  public void HasPrefix_AnyText_TellsWhetherAWordStartsWithIt(string prefix, bool expected) =>
    Assert.Equal(expected, Read(Write(Words)).HasPrefix(prefix));

  [Fact]
  [Trait("Requirement", "NFR-1")]
  public void Lookups_KnownAndUnknownWords_AllocateNothing()
  {
    var words = Read(Write(Words));
    words.TryGetWord("рука", out _);
    words.HasPrefix("рук");

    var before = GC.GetAllocatedBytesForCurrentThread();
    for (var i = 0; i < 100; i++)
    {
      words.TryGetWord("рука", out _);
      words.TryGetWord("hand", out _);
      words.HasPrefix("рук");
    }

    Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
  }

  [Fact]
  [Trait("Requirement", "AL-7")]
  public void Write_OtherOrder_GivesIdenticalBytes()
  {
    var entries = Entries(Words).ToArray();
    using var stream = new MemoryStream();
    WordListWriter.Write(stream, Language.Russian, entries.Reverse());

    Assert.Equal(Write(Words), stream.ToArray());
  }

  [Fact]
  [Trait("Requirement", "AL-7")]
  public void Write_WordsWithEqualEndings_SharesThem() =>
    // Only the edges for the first letters and their values may be new.
    Assert.True(Write("рука", "руки", "мука", "муки").Length - Write("рука", "руки").Length <= 5 + 2);

  [Fact]
  [Trait("Requirement", "AL-7")]
  public void Read_EmptyList_KnowsNothing()
  {
    var words = Read(Write());

    Assert.Equal(0, words.Count);
    Assert.False(words.HasPrefix(""));
    Assert.False(words.TryGetWord("я", out _));
  }

  [Theory]
  [InlineData("рука", "Рука")]
  [InlineData("елка", "ёлка")]
  [InlineData("hand")]
  [InlineData("")]
  [Trait("Requirement", "AL-7")]
  public void Write_InvalidWords_Throws(params string[] words) =>
    Assert.Throws<ArgumentException>(() => Write(words));

  [Fact]
  [Trait("Requirement", "AL-7")]
  public void Read_TruncatedAnywhere_Throws()
  {
    var file = Write(Words);

    Assert.All(Enumerable.Range(0, file.Length), length => Assert.Throws<LanguageDataException>(() => Read(file[..length])));
  }

  [Fact]
  [Trait("Requirement", "AL-7")]
  public void Read_AnyChangedByte_Throws()
  {
    var file = Write(Words);

    Assert.All(Enumerable.Range(0, file.Length), position =>
    {
      var damaged = file.ToArray();
      damaged[position] ^= 0x41;
      Assert.Throws<LanguageDataException>(() => Read(damaged));
    });
    Assert.Throws<LanguageDataException>(() => Read([.. file, 0]));
  }

  [Fact]
  [Trait("Requirement", "AL-7")]
  public void Read_ChangedStructureWithValidChecksum_ThrowsOrReturnsWithoutOtherErrors()
  {
    // A graph with a cycle or a wrong index must not reach the keyboard hook.
    var file = Write(Words);
    var valueStart = file.Length - SHA256.HashSizeInBytes - Words.Length;

    Assert.All(Enumerable.Range(FileHeaderSize, valueStart - FileHeaderSize), position =>
      Assert.All(new byte[] { 0x01, 0x1F, 0x40, 0x80, 0xFF }, change =>
      {
        var damaged = file.ToArray();
        damaged[position] ^= change;
        Seal(damaged);
        var exception = Record.Exception(() => LookUpAll(Read(damaged)));
        Assert.True(exception is null or LanguageDataException);
      }));
  }

  [Fact]
  [Trait("Requirement", "AL-7")]
  public void Read_OtherVersionLanguageOrKind_Throws()
  {
    var file = Write(Words);
    var newer = file.ToArray();
    BinaryPrimitives.WriteUInt16LittleEndian(newer.AsSpan(4), 2);
    Seal(newer);

    Assert.Contains("version", Assert.Throws<LanguageDataException>(() => Read(newer)).Message, StringComparison.Ordinal);
    Assert.Throws<LanguageDataException>(() => WordList.Read(new MemoryStream(file), Language.English));
    Assert.Throws<LanguageDataException>(() => TrigramModel.Read(new MemoryStream(file), Language.Russian));
  }

  private static void LookUpAll(WordList words)
  {
    foreach (var word in Words)
    {
      words.TryGetWord(word, out _);
      words.HasPrefix(word);
    }
  }

  private static void Seal(byte[] file) =>
    SHA256.HashData(file.AsSpan(..^SHA256.HashSizeInBytes), file.AsSpan(file.Length - SHA256.HashSizeInBytes));

  private static byte[] Write(params string[] words)
  {
    using var stream = new MemoryStream();
    WordListWriter.Write(stream, Language.Russian, Entries(words));

    return stream.ToArray();
  }

  private static IEnumerable<KeyValuePair<string, WordInfo>> Entries(string[] words) =>
    words.Select((word, index) => KeyValuePair.Create(word, new WordInfo((byte)(index + 1))));

  private static WordList Read(byte[] file) => WordList.Read(new MemoryStream(file), Language.Russian);
}
