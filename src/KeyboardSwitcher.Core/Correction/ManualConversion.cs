using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>Finds the other variant of a word for <c>Pause</c> (FR-30, FR-31). Rules do not matter here (FR-55).</summary>
internal static class ManualConversion
{
  /// <summary>Writes the other variant.</summary>
  /// <param name="word">The word. It must not be empty, and its text must be known.</param>
  /// <param name="layouts">The working layouts.</param>
  /// <param name="corrector">The corrector, or null without the data files.</param>
  /// <param name="destination">Gets the text, one character for each key.</param>
  /// <param name="layout">The layout of the new text, or null for a foreign one.</param>
  /// <returns>False if the keys cannot be read.</returns>
  public static bool TryConvert(
    BufferedWord word,
    WorkingLayouts layouts,
    WordCorrector? corrector,
    Span<char> destination,
    out Language? layout)
  {
    if (!word.PreviousText.IsEmpty)
    {
      layout = word.PreviousLayout;
      ReadOrKeep(word, layout is { } previous ? layouts[previous] : null, destination);
      word.PreviousText.CopyTo(destination);
      return true;
    }

    if (word.TypedLayouts.Contains(null))
    {
      if (corrector is null)
      {
        // Foreign layouts are mostly Latin, so the text already looks English. The user wants the other variant.
        layout = word.Phrase.Language ?? Language.Russian;
        ReadOrKeep(word, layouts[layout.Value], destination);
        return true;
      }

      var isRead = corrector.TryReadForeignInput(word.Keys, layouts, word.Phrase.Language, destination, out var language);
      layout = language;
      return isRead;
    }

    // Who changes the layout inside a word wants the whole word in the last one.
    var last = word.Layout!.Value;
    layout = word.IsMixed ? last : last == Language.Russian ? Language.English : Language.Russian;
    ReadOrKeep(word, layouts[layout.Value], destination);
    return true;
  }

  /// <summary>Reads the keys. What the layout cannot type stays as it is, like in the conversion of selected text.</summary>
  private static void ReadOrKeep(BufferedWord word, KeyboardLayout? layout, Span<char> destination)
  {
    for (var i = 0; i < word.Length; i++)
    {
      var character = layout?.GetCharacter(word.Keys[i]) ?? KeyboardLayout.NoCharacter;
      destination[i] = character == KeyboardLayout.NoCharacter ? word.Text[i] : character;
    }
  }
}
