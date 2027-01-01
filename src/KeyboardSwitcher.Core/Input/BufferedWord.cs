using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Input;

/// <summary>
/// A view of one word in the <see cref="InputBuffer"/>. It shows the memory of the buffer, so it is valid only until the
/// next change of the buffer.
/// </summary>
public readonly ref struct BufferedWord
{
  private readonly WordSlot _slot;

  internal BufferedWord(WordSlot slot) => _slot = slot;

  /// <summary>The number of keys, and also of characters on the screen if <see cref="IsTextKnown"/>.</summary>
  public int Length => _slot.Length;

  /// <summary>Whether no key of a word is in the buffer.</summary>
  public bool IsEmpty => Length == 0;

  /// <summary>The pressed keys. A replacement of the text does not change them.</summary>
  public ReadOnlySpan<KeyStroke> Keys => _slot.Keys;

  /// <summary>The layout that was on for each key, null for a foreign one (FR-5).</summary>
  public ReadOnlySpan<Language?> TypedLayouts => _slot.TypedLayouts;

  /// <summary>
  /// The text on the screen, one character for each key. After a correction it can differ from every reading of the keys,
  /// for example in the letter case.
  /// </summary>
  public ReadOnlySpan<char> Text => _slot.Text;

  /// <summary>
  /// False if a key has no single character, for example a dead key. Then the length on the screen is not known either,
  /// and the word must not be replaced.
  /// </summary>
  public bool IsTextKnown => !Text.Contains(KeyboardLayout.NoCharacter);

  /// <summary>
  /// The layout of the text on the screen: the one of the last replacement, or the one in which the keys were typed.
  /// Null means a foreign layout or no word. If <see cref="IsMixed"/>, it is the layout of the last character.
  /// </summary>
  public Language? Layout => _slot.Layout;

  /// <summary>
  /// True if the user changed the layout inside the word. All keys since the last boundary still are one word, but no
  /// single layout reads them as the text on the screen.
  /// </summary>
  public bool IsMixed => _slot.IsMixed;

  /// <summary>
  /// The text that the last replacement deleted, for the first keys of the word. It is shorter than the word if the user
  /// typed on after the replacement, and empty without a replacement. The other variant of the later keys is their
  /// reading in <see cref="PreviousLayout"/>.
  /// </summary>
  public ReadOnlySpan<char> PreviousText => _slot.PreviousText;

  /// <summary>The value of <see cref="Layout"/> before the last replacement.</summary>
  public Language? PreviousLayout => _slot.PreviousLayout;

  /// <summary>The kind of the last replacement.</summary>
  public WordChange LastChange => _slot.LastChange;

  /// <summary>What is known about the beginning of the word.</summary>
  public WordStart Start => _slot.Start;

  /// <summary>The context that the previous words of the phrase give to this word (AL-3).</summary>
  public PhraseContext Phrase => _slot.Phrase;

  /// <summary>
  /// Whether another word stands before this one in the phrase. A number counts too, although <see cref="Phrase"/> does
  /// not know its language.
  /// </summary>
  public bool HasWordBefore => _slot.HasWordBefore;

  /// <summary>Returns what touches the word (FR-17).</summary>
  /// <param name="after">
  /// The character of the boundary key that is about to end the word, or <see cref="KeyboardLayout.NoCharacter"/> for
  /// Enter, Tab and an unfinished word.
  /// </param>
  public WordSurroundings GetSurroundings(char after = KeyboardLayout.NoCharacter) =>
    _slot.Surroundings with { After = char.IsWhiteSpace(after) ? KeyboardLayout.NoCharacter : after };

  /// <summary>Hides the word: typed text must not reach a log (SEC-2).</summary>
  public override string ToString() => nameof(BufferedWord);
}
