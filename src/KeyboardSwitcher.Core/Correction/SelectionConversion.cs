using System.Diagnostics.CodeAnalysis;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>Finds the other variant of a selected text for <c>Shift+Pause</c> (FR-33). Rules do not matter here (FR-55).</summary>
/// <remarks>
/// The whole text goes one way: from the layout that types more of its letters. What this layout cannot type stays, so
/// in "ghbdtn мир" the part that is right already is not harmed. Selected again, a text with letters of one alphabet
/// comes back.
/// </remarks>
public static class SelectionConversion
{
  /// <summary>Converts the text.</summary>
  /// <param name="text">The selected text. It can have several lines.</param>
  /// <param name="layouts">The working layouts.</param>
  /// <param name="activeLayout">
  /// The layout that is on, or null for a foreign one. It decides if the letters do not, because a wrong text was
  /// usually typed just before.
  /// </param>
  /// <param name="converted">The new text, with the same length.</param>
  /// <param name="layout">The layout of the new text.</param>
  /// <returns>False if the text would stay the same, for example a number.</returns>
  public static bool TryConvert(
    string text,
    WorkingLayouts layouts,
    Language? activeLayout,
    [NotNullWhen(true)] out string? converted,
    out Language layout)
  {
    ArgumentNullException.ThrowIfNull(text);
    ArgumentNullException.ThrowIfNull(layouts);

    var source = FindSource(text, layouts, activeLayout);
    layout = source == Language.Russian ? Language.English : Language.Russian;
    converted = layouts.Convert(text, source).Text;
    if (converted == text)
    {
      converted = null;
    }

    return converted is not null;
  }

  private static Language FindSource(string text, WorkingLayouts layouts, Language? activeLayout)
  {
    var balance = 0;
    foreach (var character in text)
    {
      if (char.IsLetter(character))
      {
        balance += layouts.Russian.TryGetStroke(character, out _) ? 1 : 0;
        balance -= layouts.English.TryGetStroke(character, out _) ? 1 : 0;
      }
    }

    // Foreign layouts are mostly Latin, so such a text looks like English.
    return balance switch
    {
      > 0 => Language.Russian,
      < 0 => Language.English,
      _ => activeLayout ?? Language.English,
    };
  }
}
