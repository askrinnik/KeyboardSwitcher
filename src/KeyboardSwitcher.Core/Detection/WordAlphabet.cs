using System.Diagnostics.CodeAnalysis;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Detection;

/// <summary>
/// The letters of the words of one language and the only definition of how a word is normalised: lower case, <c>ё</c>
/// becomes <c>е</c>, because most people do not type it, and a typographic apostrophe becomes a plain one.
/// </summary>
public sealed class WordAlphabet
{
  private const char TypographicApostrophe = '\u2019';

  // The apostrophe is a letter because it is inside English words and shares its key with a Russian letter.
  private static readonly WordAlphabet Russian = new("абвгдежзийклмнопрстуфхцчшщъыьэюя", ('ё', 'е'));
  private static readonly WordAlphabet English = new("'abcdefghijklmnopqrstuvwxyz", (TypographicApostrophe, '\''));

  private readonly string _letters;

  // One more than the index of the letter, zero for all other characters.
  private readonly byte[] _codes = new byte[TypographicApostrophe + 1];

  private WordAlphabet(string letters, (char Variant, char Letter) alias)
  {
    _letters = letters;
    for (var i = 0; i < letters.Length; i++)
    {
      SetCode(letters[i], i);
    }

    SetCode(alias.Variant, letters.IndexOf(alias.Letter, StringComparison.Ordinal));
  }

  /// <summary>The number of letters.</summary>
  public int Count => _letters.Length;

  /// <summary>Returns the alphabet of a language.</summary>
  public static WordAlphabet Of(Language language) => language switch
  {
    Language.Russian => Russian,
    Language.English => English,
    _ => throw new ArgumentOutOfRangeException(nameof(language)),
  };

  /// <summary>Returns the index of a letter in any case, or -1 if no word of the language has this character.</summary>
  public int IndexOf(char character) => character < _codes.Length ? _codes[character] - 1 : -1;

  /// <summary>Gives the form of a word that the data files use.</summary>
  /// <returns>False if the text is empty or has a character that is not a letter of the language.</returns>
  public bool TryNormalize(string text, [NotNullWhen(true)] out string? word)
  {
    ArgumentNullException.ThrowIfNull(text);

    word = text.Length > 0 && text.All(character => IndexOf(character) >= 0)
      ? string.Create(text.Length, (Alphabet: this, Text: text), static (span, state) =>
      {
        for (var i = 0; i < span.Length; i++)
        {
          span[i] = state.Alphabet._letters[state.Alphabet.IndexOf(state.Text[i])];
        }
      })
      : null;

    return word is not null;
  }

  private void SetCode(char character, int index) =>
    _codes[character] = _codes[char.ToUpperInvariant(character)] = (byte)(index + 1);
}
