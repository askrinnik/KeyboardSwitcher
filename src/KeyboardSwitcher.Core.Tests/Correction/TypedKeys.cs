using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Tests.Layouts;

namespace KeyboardSwitcher.Core.Tests.Correction;

/// <summary>Finds the keys that type a text on the screen.</summary>
internal static class TypedKeys
{
  /// <summary>Uses the layout of the letters, and Shift inverted for letters if Caps Lock is on.</summary>
  public static KeyStroke[] Of(string word, bool isCapsLockOn = false)
  {
    var layout = StandardLayouts.Both[LanguageOf(word)];
    var strokes = new KeyStroke[word.Length];
    Assert.True(layout.TryGetStrokes(word, strokes));
    if (isCapsLockOn)
    {
      for (var i = 0; i < strokes.Length; i++)
      {
        var modifiers = strokes[i].Modifiers | KeyModifiers.CapsLock;
        strokes[i] = strokes[i] with
        {
          Modifiers = char.IsLetter(word[i]) ? modifiers ^ KeyModifiers.Shift : modifiers,
        };
      }
    }

    // The test data has to be what the layout really types.
    var reading = new char[word.Length];
    Assert.True(layout.Read(strokes, reading));
    Assert.Equal(word, new string(reading));
    return strokes;
  }

  public static Language LanguageOf(string text) =>
    text.Any(character => character is (>= 'А' and <= 'я') or 'ё' or 'Ё') ? Language.Russian : Language.English;
}
