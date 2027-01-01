namespace KeyboardSwitcher.Core.Layouts;

/// <summary>The two layouts that the user assigned to Russian and English.</summary>
public sealed class WorkingLayouts
{
  /// <summary>Creates the pair.</summary>
  public WorkingLayouts(KeyboardLayout russian, KeyboardLayout english)
  {
    ArgumentNullException.ThrowIfNull(russian);
    ArgumentNullException.ThrowIfNull(english);

    Russian = russian;
    English = english;
  }

  /// <summary>The layout for Russian text.</summary>
  public KeyboardLayout Russian { get; }

  /// <summary>The layout for English text.</summary>
  public KeyboardLayout English { get; }

  /// <summary>Returns the layout of a language.</summary>
  public KeyboardLayout this[Language language] => language switch
  {
    Language.Russian => Russian,
    Language.English => English,
    _ => throw new ArgumentOutOfRangeException(nameof(language)),
  };

  /// <summary>Returns the layout that is not the layout of <paramref name="language"/>.</summary>
  public KeyboardLayout OtherThan(Language language) =>
    this[language == Language.Russian ? Language.English : Language.Russian];

  /// <summary>
  /// Tells whether a key ends a word when the layout of <paramref name="active"/> is on: it types white space, or a
  /// punctuation mark that is not a letter in the other layout. Enter and Tab have no character, so the caller
  /// recognises them by the key.
  /// </summary>
  public bool IsWordBoundary(KeyStroke stroke, Language active)
  {
    var character = this[active].GetCharacter(stroke);

    return char.IsWhiteSpace(character) || (char.IsPunctuation(character) && !OtherThan(active).IsLetter(stroke));
  }

  /// <summary>
  /// Converts text that was typed in the layout of <paramref name="source"/> to the other layout. A character that has
  /// no key in the source layout, or whose key has no character in the other one, stays unchanged and is reported.
  /// </summary>
  public TextConversion Convert(string text, Language source)
  {
    ArgumentNullException.ThrowIfNull(text);

    var from = this[source];
    var to = OtherThan(source);
    var result = text.ToCharArray();
    var unconverted = new List<int>();
    for (var i = 0; i < result.Length; i++)
    {
      var converted = from.TryGetStroke(result[i], out var stroke)
        ? to.GetCharacter(stroke)
        : KeyboardLayout.NoCharacter;
      if (converted == KeyboardLayout.NoCharacter)
      {
        unconverted.Add(i);
      }
      else
      {
        result[i] = converted;
      }
    }

    return new TextConversion(new string(result), unconverted);
  }
}
