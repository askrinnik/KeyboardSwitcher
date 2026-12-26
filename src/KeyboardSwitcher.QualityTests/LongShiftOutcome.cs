namespace KeyboardSwitcher.QualityTests;

/// <summary>What the program did with one word in which Shift was held for two letters (FR-21).</summary>
/// <param name="Meant">The word with one capital, with the marks that are no boundary.</param>
/// <param name="Screen">The text on the screen after the end of the word.</param>
/// <param name="Letters">The number of letters.</param>
/// <param name="StartedWrong">Whether the wrong layout was on too.</param>
internal sealed record LongShiftOutcome(string Meant, string Screen, int Letters, bool StartedWrong)
{
  /// <summary>Whether the text is what the user meant.</summary>
  public bool IsRepaired => Screen == Meant;

  /// <summary>Whether at least the layout is right.</summary>
  public bool IsLayoutRight => string.Equals(Screen, Meant, StringComparison.OrdinalIgnoreCase);
}
