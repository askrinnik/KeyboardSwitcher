using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Detection;

/// <summary>Writes the file that <see cref="TrigramModel"/> reads.</summary>
public static class TrigramModelWriter
{
  /// <summary>Writes the model of a language.</summary>
  /// <param name="stream">The destination.</param>
  /// <param name="language">The language.</param>
  /// <param name="logProbabilities">
  /// Natural logarithms by the first, second and third symbol. Symbol 0 is the boundary of a word, symbol N is letter
  /// N - 1 of the <see cref="WordAlphabet"/>.
  /// </param>
  /// <exception cref="ArgumentException">The table has a wrong size or a value that is not a probability.</exception>
  public static void Write(Stream stream, Language language, double[,,] logProbabilities)
  {
    ArgumentNullException.ThrowIfNull(logProbabilities);

    var symbols = WordAlphabet.Of(language).Count + 1;
    if (Enumerable.Range(0, 3).Any(dimension => logProbabilities.GetLength(dimension) != symbols))
    {
      throw new ArgumentException("The table does not fit the alphabet.", nameof(logProbabilities));
    }

    var payload = logProbabilities.Cast<double>()
      .Select(value => value <= 0
        ? (byte)Math.Min(Math.Round(-value * TrigramModel.StepsPerUnit), byte.MaxValue)
        : throw new ArgumentException("A value is not the logarithm of a probability.", nameof(logProbabilities)))
      .ToArray();
    DataFile.Write(stream, DataFileKind.Trigrams, language, payload);
  }
}
