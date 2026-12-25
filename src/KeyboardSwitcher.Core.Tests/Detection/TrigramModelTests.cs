using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Tests.Detection;

public class TrigramModelTests
{
  private const int Symbols = 28;

  [Fact]
  [Trait("Requirement", "AL-2")]
  public void GetLogProbability_WrittenValues_ReturnsThemRounded()
  {
    var table = new double[Symbols, Symbols, Symbols];
    table[0, 0, 2] = -1.5;
    table[2, 3, 4] = -2.03;
    table[3, 4, 0] = -100;
    var model = WriteAndRead(table);

    Assert.Equal(-1.5, model.GetLogProbability(TrigramModel.Boundary, TrigramModel.Boundary, 'a'));
    Assert.Equal(-2, model.GetLogProbability('A', 'b', 'c'));
    Assert.Equal(TrigramModel.MinLogProbability, model.GetLogProbability('b', 'c', TrigramModel.Boundary));
    Assert.Equal(0, model.GetLogProbability('c', 'b', 'a'));
  }

  [Theory]
  [InlineData('ф', 'a', 'a')]
  [InlineData('a', '1', 'a')]
  [InlineData('a', 'a', '\0')]
  [Trait("Requirement", "AL-2")]
  public void GetLogProbability_CharacterOutsideTheAlphabet_ReturnsTheLowestValue(char first, char second, char third) =>
    Assert.Equal(
      TrigramModel.MinLogProbability,
      WriteAndRead(new double[Symbols, Symbols, Symbols]).GetLogProbability(first, second, third));

  [Fact]
  [Trait("Requirement", "AL-7")]
  public void Write_InvalidTable_Throws()
  {
    var positive = new double[Symbols, Symbols, Symbols];
    positive[1, 1, 1] = 0.1;

    Assert.Throws<ArgumentException>(() => WriteAndRead(positive));
    Assert.Throws<ArgumentException>(() => WriteAndRead(new double[Symbols, Symbols, Symbols + 1]));
  }

  [Fact]
  [Trait("Requirement", "AL-7")]
  public void Read_TruncatedFile_Throws()
  {
    using var stream = new MemoryStream();
    TrigramModelWriter.Write(stream, Language.English, new double[Symbols, Symbols, Symbols]);
    stream.SetLength(stream.Length - 1);
    stream.Position = 0;

    Assert.Throws<LanguageDataException>(() => TrigramModel.Read(stream, Language.English));
  }

  private static TrigramModel WriteAndRead(double[,,] table)
  {
    using var stream = new MemoryStream();
    TrigramModelWriter.Write(stream, Language.English, table);
    stream.Position = 0;

    return TrigramModel.Read(stream, Language.English);
  }
}
