using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Detection;

/// <summary>
/// The probability of a letter after two other letters in one language. Lookups allocate nothing.
/// </summary>
/// <remarks>
/// The payload of the file has one byte for each combination of three symbols: the negative natural logarithm of the
/// probability in steps of 1/16. Symbol 0 is the boundary of a word, then come the letters of the alphabet. The third
/// symbol changes first.
/// </remarks>
public sealed class TrigramModel
{
  /// <summary>
  /// Stands for the place before the first and after the last letter of a word. The first letter has two of them before
  /// it.
  /// </summary>
  public const char Boundary = ' ';

  internal const double StepsPerUnit = 16;

  private readonly WordAlphabet _alphabet;
  private readonly byte[] _values;

  private TrigramModel(WordAlphabet alphabet, byte[] values)
  {
    _alphabet = alphabet;
    _values = values;
  }

  /// <summary>The lowest value of the model. A character outside the alphabet also has it.</summary>
  public static double MinLogProbability => -byte.MaxValue / StepsPerUnit;

  /// <summary>Reads a file that <see cref="TrigramModelWriter"/> wrote.</summary>
  /// <exception cref="LanguageDataException">The file is damaged, truncated, unsupported or not for the language.</exception>
  public static TrigramModel Read(Stream stream, Language language)
  {
    var alphabet = WordAlphabet.Of(language);
    var values = DataFile.Read(stream, DataFileKind.Trigrams, language);
    var symbols = alphabet.Count + 1;

    return values.Length == symbols * symbols * symbols
      ? new TrigramModel(alphabet, values)
      : throw DataFile.Damaged();
  }

  /// <summary>Returns the natural logarithm of the probability of the third character after the first two.</summary>
  public double GetLogProbability(char first, char second, char third)
  {
    var (a, b, c) = (SymbolOf(first), SymbolOf(second), SymbolOf(third));
    var symbols = _alphabet.Count + 1;

    return a < 0 || b < 0 || c < 0
      ? MinLogProbability
      : -_values[(((a * symbols) + b) * symbols) + c] / StepsPerUnit;
  }

  private int SymbolOf(char character)
  {
    var index = _alphabet.IndexOf(character);
    return index >= 0 ? index + 1 : character == Boundary ? 0 : -1;
  }
}
