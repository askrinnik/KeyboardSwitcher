namespace KeyboardSwitcher.QualityTests;

/// <summary>A number of the report.</summary>
/// <param name="Name">The name in the table.</param>
/// <param name="Measure">Counts it in the measurements of one sample.</param>
internal sealed record QualityMetric(string Name, Func<SampleMeasurement, Rate> Measure)
{
  /// <summary>PRD: words typed correctly that the program changed, inside or at the end.</summary>
  public static QualityMetric FalseCorrections { get; } =
    new("False corrections", sample => Changed(sample.Normal));

  /// <summary>PRD: wrong words after correct ones or at the start of a sentence that came out as the user meant.</summary>
  public static QualityMetric LongWords { get; } =
    new("Fixed, 4+ letters", sample => Fixed(sample.Normal, word => word.Letters >= 4));

  /// <summary>PRD: the same for short words, if the detector had an opinion about earlier words.</summary>
  public static QualityMetric ShortWordsWithContext { get; } =
    new("Fixed, 2-3 letters, context", sample => Fixed(sample.Normal, word => word is { Letters: 2 or 3, HasContext: true }));

  /// <summary>
  /// All numbers. "Fixed" compares the text of the word with the meant text, with the marks that belong to the word for
  /// the program. A mark that ends the word is not part of it: the comma of a Russian sentence is "?" in the English
  /// layout, and the program keeps the key that ended the word (FR-13). Such words have their own line.
  /// </summary>
  public static IReadOnlyList<QualityMetric> All { get; } =
  [
    FalseCorrections,
    new("  of them inside the word", sample => Rate.Of(sample.Normal.Correct, word => word.IsCorrectedInside)),
    new("  word with a mark key at its edge", sample => Rate.Of(sample.Normal.Correct.Where(word => word.HasMarkKeyAtEdge), word => word.IsCorrected)),
    LongWords,
    new("  4+ letters, no context", sample => Fixed(sample.Normal, word => word is { Letters: >= 4, HasContext: false })),
    ShortWordsWithContext,
    new("  2-3 letters, no context", sample => Fixed(sample.Normal, word => word is { Letters: 2 or 3, HasContext: false })),
    new("Fixed, 1 letter, context", sample => Fixed(sample.Normal, word => word is { Letters: 1, HasContext: true })),
    new("  1 letter, no context", sample => Fixed(sample.Normal, word => word is { Letters: 1, HasContext: false })),
    new("Fixed, mark key at the edge", sample => Fixed(sample.Normal, word => word.HasMarkKeyAtEdge)),
    new("Fixed before the last key, 5+ letters", sample => Rate.Of(sample.Normal.SingleWrong.Where(word => word.Letters >= 5), word => word is { IsCorrectedInside: true, IsRight: true })),
    new("Fixed, but the mark after it is wrong", sample => Rate.Of(sample.Normal.SingleWrong.Where(word => word.IsRight), word => !word.IsEndMarkRight)),
    new("Wrong start: right at word 1", sample => RightBy(sample.Normal, 1)),
    new("Wrong start: right by word 2", sample => RightBy(sample.Normal, 2)),
    new("Wrong start: right by word 3", sample => RightBy(sample.Normal, 3)),
    new("Careful: false corrections", sample => Changed(sample.Careful)),
    new("Careful: fixed, 4+ letters", sample => Fixed(sample.Careful, word => word.Letters >= 4)),
    new("Careful: fixed, 2-3 letters, context", sample => Fixed(sample.Careful, word => word is { Letters: 2 or 3, HasContext: true })),
  ];

  private static Rate Changed(QualityMeasurement measurement) => Rate.Of(measurement.Correct, word => word.IsCorrected);

  private static Rate Fixed(QualityMeasurement measurement, Func<WordOutcome, bool> filter) =>
    Rate.Of(measurement.SingleWrong.Where(filter), word => word.IsRight);

  private static Rate RightBy(QualityMeasurement measurement, int word) =>
    Rate.Of(measurement.WrongStartSentences, sentence => sentence.FirstRightWord <= word);
}
