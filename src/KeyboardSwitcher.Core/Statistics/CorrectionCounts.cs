using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Statistics;

/// <summary>How many corrections there were, for one day or for a longer time. It has nothing but numbers (SEC-6).</summary>
/// <param name="ToRussian">Words whose layout the program corrected to Russian.</param>
/// <param name="ToEnglish">Words whose layout the program corrected to English.</param>
/// <param name="LetterCase">Words of which the program corrected only the letter case.</param>
/// <param name="Rule">Words that the program changed because of a rule "always this variant".</param>
/// <param name="Undone">Automatic corrections that the user took back.</param>
/// <param name="ManualWord">Words that the user converted.</param>
/// <param name="ManualSelection">Selected texts that the user converted.</param>
public readonly record struct CorrectionCounts(
  long ToRussian,
  long ToEnglish,
  long LetterCase,
  long Rule,
  long Undone,
  long ManualWord,
  long ManualSelection)
{
  /// <summary>Corrections of the layout in both directions.</summary>
  public long Layout => ToRussian + ToEnglish;

  /// <summary>All corrections that the program made itself.</summary>
  public long Automatic => Layout + LetterCase + Rule;

  /// <summary>All conversions by a hotkey.</summary>
  public long Manual => ManualWord + ManualSelection;

  /// <summary>
  /// The share of the automatic corrections that the user did not take back, in whole percent, or null without corrections
  /// (FR-111).
  /// </summary>
  /// <remarks>
  /// It is rounded down, so 100 always means that nothing was taken back. The correction of a word can belong to the day
  /// before its undo, so there can be more undone corrections than corrections.
  /// </remarks>
  public int? Accuracy => Automatic == 0 ? null : (int)(Math.Max(0, Automatic - Undone) * 100 / Automatic);

  /// <summary>Adds the numbers of two times.</summary>
  public static CorrectionCounts operator +(CorrectionCounts first, CorrectionCounts second) => new(
    first.ToRussian + second.ToRussian,
    first.ToEnglish + second.ToEnglish,
    first.LetterCase + second.LetterCase,
    first.Rule + second.Rule,
    first.Undone + second.Undone,
    first.ManualWord + second.ManualWord,
    first.ManualSelection + second.ManualSelection);

  /// <inheritdoc cref="op_Addition"/>
  public static CorrectionCounts Add(CorrectionCounts left, CorrectionCounts right) => left + right;

  /// <summary>Returns what one report adds: one correction, or nothing if the text stayed or it is a repetition.</summary>
  /// <remarks>It allocates nothing, because the input thread calls it (NFR-2).</remarks>
  public static CorrectionCounts Of(in CorrectionReport report) => report switch
  {
    { IsTextChanged: false } or { IsRepetition: true } => default,
    { Kind: CorrectionKind.Undo } => new() { Undone = 1 },
    { Kind: CorrectionKind.Manual } => new() { ManualWord = 1 },
    { Kind: CorrectionKind.Selection } => new() { ManualSelection = 1 },
    { Reason: CorrectionReason.LetterCase } => new() { LetterCase = 1 },
    { Reason: CorrectionReason.Rule } => new() { Rule = 1 },
    { To: Language.Russian } => new() { ToRussian = 1 },
    _ => new() { ToEnglish = 1 },
  };
}
