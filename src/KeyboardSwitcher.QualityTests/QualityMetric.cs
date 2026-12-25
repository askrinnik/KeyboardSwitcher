namespace KeyboardSwitcher.QualityTests;

/// <summary>A number of the report.</summary>
/// <param name="Name">The name in the table.</param>
/// <param name="Measure">Counts it in a measurement.</param>
internal sealed record QualityMetric(string Name, Func<QualityMeasurement, Rate> Measure)
{
  /// <summary>PRD: words typed correctly in which the program changed the layout or the letter case.</summary>
  public static QualityMetric FalseCorrections { get; } =
    new("False corrections", sample => Rate.Of(sample.Correct, word => word.IsCorrected));

  /// <summary>PRD: wrong words after correct ones or at the start of a sentence that came out as the user meant.</summary>
  public static QualityMetric LongWords { get; } =
    new("Fixed, 4+ letters", sample => Fixed(sample, word => word.Letters >= 4));

  /// <summary>PRD: the same for short words, if the program had an opinion about earlier words.</summary>
  public static QualityMetric ShortWordsWithContext { get; } =
    new("Fixed, 2-3 letters, context", sample => Fixed(sample, word => word is { Letters: 2 or 3, HasContext: true }));

  /// <summary>All wrong words, for text that has no targets.</summary>
  public static QualityMetric AllWords { get; } = new("Fixed", sample => Fixed(sample, _ => true));

  /// <summary>The numbers that the PRD has targets for.</summary>
  public static IReadOnlyList<QualityMetric> Targets { get; } = [FalseCorrections, LongWords, ShortWordsWithContext];

  /// <summary>
  /// All numbers. "Fixed" compares the text of the word with the meant text, with the marks that belong to the word for
  /// the program. A mark that ends the word is not part of it: the comma of a Russian sentence is "?" in the English
  /// layout, and the program keeps the key that ended the word (FR-13). Such words have their own line.
  /// </summary>
  public static IReadOnlyList<QualityMetric> All { get; } =
  [
    FalseCorrections,
    new("  of them only the letter case", sample => Rate.Of(sample.Correct, word => word.IsLetterCaseCorrected)),
    new("  of them inside the word", sample => Rate.Of(sample.Correct, word => word.IsCorrectedInside)),
    new("  word with a mark key at its edge", sample => Rate.Of(sample.Correct.Where(word => word.HasMarkKeyAtEdge), word => word.IsCorrected)),
    LongWords,
    new("  4+ letters, no context", sample => Fixed(sample, word => word is { Letters: >= 4, HasContext: false })),
    ShortWordsWithContext,
    new("  2-3 letters, no context", sample => Fixed(sample, word => word is { Letters: 2 or 3, HasContext: false })),
    new("Fixed, 1 letter, context", sample => Fixed(sample, word => word is { Letters: 1, HasContext: true })),
    new("  1 letter, no context", sample => Fixed(sample, word => word is { Letters: 1, HasContext: false })),
    new("Fixed, mark key at the edge", sample => Fixed(sample, word => word.HasMarkKeyAtEdge)),
    new("Fixed before the last key, 5+ letters", sample => Rate.Of(sample.SingleWrong.Where(word => word.Letters >= 5), word => word is { IsCorrectedInside: true, IsRight: true })),
    new("Fixed, but the mark after it is wrong", sample => Rate.Of(sample.SingleWrong.Where(word => word.IsRight), word => !word.IsEndMarkRight)),
    new("Wrong start: right at word 1", sample => RightBy(sample, 1)),
    new("Wrong start: right by word 2", sample => RightBy(sample, 2)),
    new("Wrong start: right by word 3", sample => RightBy(sample, 3)),
  ];

  private static Rate Fixed(QualityMeasurement measurement, Func<WordOutcome, bool> filter) =>
    Rate.Of(measurement.SingleWrong.Where(filter), word => word.IsRight);

  private static Rate RightBy(QualityMeasurement measurement, int word) =>
    Rate.Of(measurement.WrongStartSentences, sentence => sentence.FirstRightWord <= word);
}
