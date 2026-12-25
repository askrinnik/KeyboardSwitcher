namespace KeyboardSwitcher.Core.Detection;

/// <summary>What the word list knows about a word. It is one byte in the data file.</summary>
/// <param name="Value">Bits 0 to 6 are the frequency level, bit 7 marks a technical term.</param>
public readonly record struct WordInfo(byte Value)
{
  private const int TechnicalTermFlag = 0x80;
  private const int MaxLevel = 0x7F;
  private const double LevelsPerUnit = 6;

  /// <summary>
  /// True for a word of our own list of technical terms. Subtitles have few of them, so their frequency is too low for
  /// technical text and the score may need a minimum.
  /// </summary>
  public bool IsTechnicalTerm => (Value & TechnicalTermFlag) != 0;

  /// <summary>False if the sources have the word but no count for it.</summary>
  public bool HasFrequency => (Value & MaxLevel) != 0;

  /// <summary>
  /// The natural logarithm of the uses per billion words, in steps of 1/6. It is relative, so the values of both
  /// languages can be compared. Zero if there is no count.
  /// </summary>
  public double LogFrequency => (Value & MaxLevel) / LevelsPerUnit;

  /// <summary>Rounds a frequency to a level.</summary>
  /// <param name="usesPerBillion">Uses per billion words of the language. Zero means that there is no count.</param>
  /// <param name="isTechnicalTerm">Whether our own list of technical terms has the word.</param>
  public static WordInfo Create(double usesPerBillion, bool isTechnicalTerm)
  {
    ArgumentOutOfRangeException.ThrowIfNegative(usesPerBillion);

    // A counted word never gets level zero, because zero means "no count".
    var level = usesPerBillion > 0
      ? (int)Math.Clamp(Math.Round(Math.Log(usesPerBillion) * LevelsPerUnit), 1, MaxLevel)
      : 0;

    return new WordInfo((byte)(level | (isTechnicalTerm ? TechnicalTermFlag : 0)));
  }
}
