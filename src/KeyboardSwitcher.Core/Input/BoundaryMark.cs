using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Input;

/// <summary>
/// One character that ended a word. If the layout was wrong for the word, it was wrong for a mark after it too, so the
/// mark follows the word (FR-13, FR-30).
/// </summary>
/// <param name="Text">The character on the screen.</param>
/// <param name="Layout">The layout of this character, or null for a foreign one.</param>
/// <param name="Key">The pressed key.</param>
internal readonly record struct BoundaryMark(char Text, Language? Layout, KeyStroke Key)
{
  // A foreign layout has no table here, and the keypad can type a character that depends on more than the layout.
  private readonly char _typedText = Text;
  private readonly Language? _typedLayout = Layout;

  private readonly bool _isReplaced;
  private readonly char _previousText;
  private readonly Language? _previousLayout;

  /// <summary>Returns the mark after the word before it was replaced.</summary>
  /// <param name="from">The layout of the word before the replacement.</param>
  /// <param name="to">The layout of the word after it.</param>
  /// <param name="isUndo">Whether the word gets its previous text again. The mark then does the same.</param>
  /// <param name="layouts">The working layouts.</param>
  public BoundaryMark Follow(Language? from, Language? to, bool isUndo, WorkingLayouts layouts)
  {
    if (isUndo && _isReplaced)
    {
      return ReplaceBy(_previousText, _previousLayout);
    }

    // A mark in another layout than the word was typed after the user or the program had changed the layout.
    if (Layout != from || from == to || char.IsWhiteSpace(Text))
    {
      return ReplaceBy(Text, Layout);
    }

    var text = to == _typedLayout ? _typedText
      : to is { } language ? layouts[language].GetCharacter(Key)
      : KeyboardLayout.NoCharacter;
    return ReplaceBy(text == KeyboardLayout.NoCharacter ? Text : text, to);
  }

  /// <summary>Hides the mark: typed text must not reach a log (SEC-2).</summary>
  public override string ToString() => nameof(BoundaryMark);

  private BoundaryMark ReplaceBy(char text, Language? layout) => new(this, text, layout);

  private BoundaryMark(BoundaryMark old, char text, Language? layout)
    : this(text, layout, old.Key)
  {
    _typedText = old._typedText;
    _typedLayout = old._typedLayout;
    _isReplaced = true;
    _previousText = old.Text;
    _previousLayout = old.Layout;
  }
}
