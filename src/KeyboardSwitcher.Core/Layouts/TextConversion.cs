namespace KeyboardSwitcher.Core.Layouts;

/// <summary>The result of a conversion of text from one working layout to the other.</summary>
public sealed class TextConversion
{
  internal TextConversion(string text, IReadOnlyList<int> unconvertedPositions)
  {
    Text = text;
    UnconvertedPositions = unconvertedPositions;
  }

  /// <summary>The converted text. It has the same length as the source.</summary>
  public string Text { get; }

  /// <summary>Positions of the characters that stay unchanged because one of the layouts does not have them.</summary>
  public IReadOnlyList<int> UnconvertedPositions { get; }

  /// <summary>True if every character was converted.</summary>
  public bool IsComplete => UnconvertedPositions.Count == 0;

  /// <summary>Hides the text: typed text must not reach a log (SEC-2).</summary>
  public override string ToString() => nameof(TextConversion);
}
