using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Input;

/// <summary>The memory for one word of the <see cref="InputBuffer"/>.</summary>
/// <remarks>
/// Every correction gives one character for each key, so all columns have the same positions:
/// <code>
/// key        g h b d | t n      the pressed keys
/// typed in   E E E E | R R      the layout that was on
/// text       п р и в | е т      what is on the screen
/// previous   g h b d |          what the last replacement deleted
///                    ReplacedLength
/// </code>
/// </remarks>
internal sealed class WordSlot
{
  /// <summary>Twice the length that is ever corrected automatically, so that <c>Pause</c> also works on a long word.</summary>
  public const int Capacity = 128;

  // The garbage collector moves other arrays and leaves copies of the typed text that nobody overwrites (SEC-2).
  private readonly KeyStroke[] _keys = GC.AllocateArray<KeyStroke>(Capacity, pinned: true);
  private readonly Language?[] _typedLayouts = GC.AllocateArray<Language?>(Capacity, pinned: true);
  private readonly char[] _text = GC.AllocateArray<char>(Capacity, pinned: true);
  private readonly char[] _previousText = GC.AllocateArray<char>(Capacity, pinned: true);

  private int _replacedLength;
  private Language? _replacedLayout;

  public int Length { get; private set; }

  /// <summary>Whether the word had more keys than the slot holds. The slot is then empty and takes no keys.</summary>
  public bool IsTooLong { get; private set; }

  public Language? PreviousLayout { get; private set; }

  public WordChange LastChange { get; private set; }

  public WordStart Start { get; set; }

  public PhraseContext Phrase { get; set; }

  /// <summary>Whether another word of the phrase stands before this one, also one that tells no language.</summary>
  public bool HasWordBefore { get; set; }

  /// <summary>What touches the word on its left side. It is known before the first key of the word.</summary>
  public WordSurroundings Surroundings { get; set; }

  public ReadOnlySpan<KeyStroke> Keys => _keys.AsSpan(0, Length);

  public ReadOnlySpan<Language?> TypedLayouts => _typedLayouts.AsSpan(0, Length);

  public ReadOnlySpan<char> Text => _text.AsSpan(0, Length);

  public ReadOnlySpan<char> PreviousText => _previousText.AsSpan(0, _replacedLength);

  /// <summary>The layout in which the last character is on the screen.</summary>
  public Language? Layout => Length == 0 ? null : GetLayout(Length - 1);

  public bool IsMixed
  {
    get
    {
      for (var i = 1; i < Length; i++)
      {
        if (GetLayout(i) != GetLayout(0))
        {
          return true;
        }
      }

      return false;
    }
  }

  /// <summary>Adds a key.</summary>
  /// <returns>False if the word has just become too long. Its keys are then overwritten.</returns>
  public bool TryAdd(KeyStroke key, char character, Language? layout)
  {
    if (Length == Capacity)
    {
      ClearKeys();
      IsTooLong = true;
      return false;
    }

    _keys[Length] = key;
    _typedLayouts[Length] = layout;
    _text[Length] = character;
    Length++;
    return true;
  }

  public void RemoveLast()
  {
    Length--;
    _keys[Length] = default;
    _typedLayouts[Length] = null;
    _text[Length] = default;
    _previousText[Length] = default;
    _replacedLength = Math.Min(_replacedLength, Length);
    if (Length == 0)
    {
      // The next key begins another word, which has no history.
      ClearKeys();
    }
  }

  public void Replace(ReadOnlySpan<char> text, Language? layout, WordChange change)
  {
    PreviousLayout = Layout;
    for (var i = 0; i < Length; i++)
    {
      // One by one, because the new text may be the previous text of this slot.
      var character = text[i];
      _previousText[i] = _text[i];
      _text[i] = character;
    }

    _replacedLength = Length;
    _replacedLayout = layout;
    LastChange = change;
  }

  public void Clear()
  {
    ClearKeys();
    Start = WordStart.Unknown;
    Phrase = default;
    HasWordBefore = false;
    Surroundings = default;
  }

  private void ClearKeys()
  {
    Array.Clear(_keys);
    Array.Clear(_typedLayouts);
    Array.Clear(_text);
    Array.Clear(_previousText);
    Length = 0;
    IsTooLong = false;
    _replacedLength = 0;
    _replacedLayout = null;
    PreviousLayout = null;
    LastChange = WordChange.None;
  }

  private Language? GetLayout(int index) => index < _replacedLength ? _replacedLayout : _typedLayouts[index];
}
