namespace KeyboardSwitcher.Core.Detection;

/// <summary>The moment of a decision about a word.</summary>
public enum WordMoment
{
  /// <summary>The word is complete.</summary>
  EndOfWord,

  /// <summary>More letters may follow (FR-10).</summary>
  InsideWord,
}
