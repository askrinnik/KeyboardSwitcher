using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Input;

/// <summary>
/// Remembers the end of the typed text: the current word, and the word before it with the boundary characters between
/// them. It decides nothing. The caller reports what happens on the keyboard and what the program changed on the screen.
/// </summary>
/// <remarks>
/// <code>
/// [finished word][boundary characters][current word]| cursor
/// </code>
/// All memory is allocated once, and a reset overwrites it (SEC-2). The buffer belongs to one thread and has no locks.
/// Methods that can forget the content return the reason if something was forgotten, for the metric.
/// </remarks>
public sealed class InputBuffer
{
  private const int BoundaryCapacity = 64;

  // The marks with their history, and their characters alone as the text on the screen.
  private readonly BoundaryMark[] _marks = GC.AllocateArray<BoundaryMark>(BoundaryCapacity, pinned: true);
  private readonly char[] _boundary = GC.AllocateArray<char>(BoundaryCapacity, pinned: true);
  private int _boundaryLength;

  // They change places at a boundary, so that no key is copied. Without boundary characters the finished word is empty.
  private WordSlot _current = new();
  private WordSlot _finished = new();

  private FieldIdentity _field;
  private bool _isSnippingExpected;

  /// <summary>
  /// The keys since the last boundary or reset. It is empty at the beginning of a word, but its phrase and its
  /// surroundings are valid then too.
  /// </summary>
  public BufferedWord CurrentWord => new(_current);

  /// <summary>
  /// The word that <c>Pause</c> changes (FR-30, FR-32): the current one, or the finished one if the cursor is behind its
  /// boundary. It is empty if the buffer knows none.
  /// </summary>
  public BufferedWord LastWord => new(LastSlot);

  /// <summary>
  /// The characters between <see cref="LastWord"/> and the cursor. They have to be deleted and typed again if this word
  /// is replaced.
  /// </summary>
  public ReadOnlySpan<char> TextAfterLastWord =>
    LastSlot == _finished ? _boundary.AsSpan(0, _boundaryLength) : [];

  /// <summary>
  /// True while the window for a screenshot has the focus after Print Screen (FR-67). Keys and clicks do not belong to
  /// the text then: the buffer ignores them, and the caller has nothing to decide.
  /// </summary>
  public bool IsWaitingForReturn { get; private set; }

  /// <summary>
  /// Whether Enter or Tab was typed since the last reset or change of the focus. In Excel this key can be the reason for
  /// the next move of the focus, and the keys after it then belong to the next cell (FR-68).
  /// </summary>
  public bool IsPhraseEnded { get; private set; }

  /// <summary>Whether a reset would forget nothing. <see cref="WordStart"/> does not count.</summary>
  internal bool IsEmpty =>
    _current is { Length: 0, IsTooLong: false } && _boundaryLength == 0 && _current.Phrase == default;

  private WordSlot LastSlot => _current.Length == 0 && _finished.Length > 0 ? _finished : _current;

  /// <summary>Adds a key that does not end the word.</summary>
  /// <param name="key">The key.</param>
  /// <param name="character">
  /// The character that the key types in the layout that is on, also in a foreign one, or
  /// <see cref="KeyboardLayout.NoCharacter"/>.
  /// </param>
  /// <param name="layout">The language of the layout that is on, or null for a foreign one (FR-5).</param>
  /// <returns>
  /// <see cref="BufferResetReason.Overflow"/> if the word has just become too long. The buffer then holds no word until
  /// the next boundary, so that a part of the long word is not taken for a word.
  /// </returns>
  public BufferResetReason? TypeKey(KeyStroke key, char character, Language? layout)
  {
    if (IsWaitingForReturn || _current.IsTooLong)
    {
      return null;
    }

    if (_current.TryAdd(key, character, layout))
    {
      return null;
    }

    ClearFinished();
    _current.Surroundings = default;
    return BufferResetReason.Overflow;
  }

  /// <summary>
  /// Adds white space or a mark that ends a word (FR-13). If the word is corrected at this moment, report it afterwards
  /// with <see cref="ReplaceLastWord"/>, so that the mark follows the word.
  /// </summary>
  /// <param name="character">The character. Enter and Tab have none, see <see cref="EndPhrase"/>.</param>
  /// <param name="phrase">
  /// The context after the word, from the decision about it. Without a current word it is not used.
  /// </param>
  /// <param name="key">The key.</param>
  /// <param name="layout">The language of the layout that is on, or null for a foreign one (FR-5).</param>
  /// <returns><see cref="BufferResetReason.Overflow"/> if there are too many boundary characters after a word.</returns>
  /// <exception cref="ArgumentException">There is no character.</exception>
  public BufferResetReason? TypeBoundary(
    char character, PhraseContext phrase, KeyStroke key = default, Language? layout = null)
  {
    if (character == KeyboardLayout.NoCharacter)
    {
      throw new ArgumentException("A boundary needs a character.", nameof(character));
    }

    if (IsWaitingForReturn)
    {
      return null;
    }

    var hasWord = _current.Length > 0;
    if (!hasWord)
    {
      phrase = _current.Phrase;
    }

    var hasWordBefore = hasWord || _current.IsTooLong || _current.HasWordBefore;
    BufferResetReason? reason = null;
    if (_boundaryLength == BoundaryCapacity && !hasWord)
    {
      // Only the old word is lost. The end of the text stays known.
      reason = _finished.Length > 0 ? BufferResetReason.Overflow : null;
      ClearFinished();
    }

    if (_boundaryLength == 0 || hasWord || _current.IsTooLong)
    {
      ClearFinished();
      (_current, _finished) = (_finished, _current);
    }

    SetMark(_boundaryLength++, new BoundaryMark(character, layout, key));
    _current.Phrase = phrase;
    _current.HasWordBefore = hasWordBefore;
    BeginWordAfterBoundary();
    return reason;
  }

  /// <summary>
  /// Enter or Tab was typed. The phrase ends, and the next word begins at a known place. The finished word is forgotten:
  /// the key may have sent a message, moved the focus, completed or indented the text, so nobody knows what is before
  /// the cursor. Typing the key again after a correction by <c>Pause</c> could also repeat its action.
  /// </summary>
  public void EndPhrase()
  {
    if (!IsWaitingForReturn)
    {
      Forget(WordStart.AfterBoundary);
      IsPhraseEnded = true;
    }
  }

  /// <summary>
  /// Backspace, also with Shift, was pressed (FR-60). Behind the last boundary character the finished word becomes the
  /// current one again, with its history. Without known text the next keys count as
  /// <see cref="WordStart.AfterDeletion"/>.
  /// </summary>
  public void Backspace()
  {
    if (IsWaitingForReturn || _current.IsTooLong)
    {
      return;
    }

    if (_current.Length > 0)
    {
      if (CurrentWord.IsTextKnown)
      {
        _current.RemoveLast();
      }
      else
      {
        // After a dead key one character on the screen can belong to two keys, so a part of the word can be left.
        Forget(WordStart.InsideText);
      }
    }
    else if (_boundaryLength == 0)
    {
      // Nobody knows how many keys are missing, so they can still be on the screen.
      Forget(_current.Start == WordStart.InsideText ? WordStart.InsideText : WordStart.AfterDeletion);
    }
    else
    {
      SetMark(--_boundaryLength, default);
      if (_boundaryLength > 0)
      {
        BeginWordAfterBoundary();
      }
      else
      {
        (_current, _finished) = (_finished, _current);
        _finished.Clear();
      }
    }
  }

  /// <summary>
  /// The next key begins a whole word, although the text before the cursor is not known (FR-60).
  /// </summary>
  /// <param name="isPhraseStart">Whether the word is the first one of a phrase. Otherwise unknown words are before it.</param>
  public void BeginWholeWord(bool isPhraseStart)
  {
    Forget(WordStart.AfterBoundary);
    _current.HasWordBefore = !isPhraseStart;
  }

  /// <summary>
  /// Writes <see cref="TextAfterLastWord"/> as it has to be after a replacement of <see cref="LastWord"/>: the marks
  /// that were typed in the layout of the word follow it (FR-30).
  /// </summary>
  /// <param name="layout">The layout of the new text of the word, or null for a foreign one.</param>
  /// <param name="layouts">The working layouts.</param>
  /// <param name="destination">Gets the text. It has the same length as before.</param>
  public void ReadTextAfterReplacement(Language? layout, WorkingLayouts layouts, Span<char> destination)
  {
    ArgumentNullException.ThrowIfNull(layouts);
    var count = TextAfterLastWord.Length;
    if (destination.Length < count)
    {
      throw new ArgumentException("The destination is shorter than the text.", nameof(destination));
    }

    for (var i = 0; i < count; i++)
    {
      destination[i] = _marks[i].Follow(LastSlot.Layout, layout, IsReplaced(LastSlot), layouts).Text;
    }
  }

  /// <summary>
  /// The program replaced <see cref="LastWord"/> on the screen, and the marks after it as
  /// <see cref="ReadTextAfterReplacement"/> tells.
  /// </summary>
  /// <param name="text">The new text, one character for each key. It may be the previous text of the word.</param>
  /// <param name="layout">The language of the layout that this text belongs to, or null for a foreign one.</param>
  /// <param name="change">The kind of the replacement.</param>
  /// <param name="layouts">The working layouts.</param>
  /// <exception cref="ArgumentException">The text does not have one character for each key.</exception>
  public void ReplaceLastWord(ReadOnlySpan<char> text, Language? layout, WordChange change, WorkingLayouts layouts)
  {
    ArgumentNullException.ThrowIfNull(layouts);
    var word = LastSlot;
    if (text.Length != word.Length)
    {
      throw new ArgumentException("The text does not have one character for each key.", nameof(text));
    }

    var oldLayout = word.Layout;
    var isUndo = IsReplaced(word);
    word.Replace(text, layout, change);
    if (word == _finished)
    {
      for (var i = 0; i < _boundaryLength; i++)
      {
        SetMark(i, _marks[i].Follow(oldLayout, layout, isUndo, layouts));
      }

      _current.Phrase = layout is { } language ? word.Phrase.After(language, word.Text) : word.Phrase;
      BeginWordAfterBoundary();
    }
  }

  /// <summary>
  /// Forgets everything and overwrites it. While <see cref="IsWaitingForReturn"/>, the reasons that come from keys and
  /// clicks have no effect (FR-67).
  /// </summary>
  /// <param name="reason">
  /// The reason. Report another field with <see cref="ChangeFocus"/> or <see cref="ContinueIn"/>, which know when the content
  /// can stay.
  /// </param>
  /// <param name="start">
  /// What is known about the next key. Give <see cref="WordStart.InsideText"/> if keys were typed that the buffer did
  /// not get.
  /// </param>
  public BufferResetReason? Reset(BufferResetReason reason, WordStart start = WordStart.Unknown)
  {
    if (IsWaitingForReturn && IsInput(reason))
    {
      return null;
    }

    _isSnippingExpected = false;
    IsPhraseEnded = false;
    var wasEmpty = IsEmpty;
    Forget(start);
    return wasEmpty ? null : reason;
  }

  /// <summary>
  /// Print Screen was pressed, alone or with any modifiers. The content stays (FR-66), and the window for a screenshot
  /// may take the focus. No time limit is needed: every other way to open this window causes a reset first.
  /// </summary>
  public void PressPrintScreen() => _isSnippingExpected = !IsWaitingForReturn;

  /// <summary>
  /// The focus is in a window or field now. Another field forgets the content (FR-64). A report of the same field again
  /// changes nothing.
  /// </summary>
  /// <param name="field">The field.</param>
  /// <param name="isSnippingWindow">Whether this is the window in which the user selects the area of a screenshot.</param>
  public BufferResetReason? ChangeFocus(FieldIdentity field, bool isSnippingWindow = false)
  {
    if (isSnippingWindow && (_isSnippingExpected || IsWaitingForReturn))
    {
      _isSnippingExpected = false;
      IsWaitingForReturn = true;
      return null;
    }

    IsWaitingForReturn = false;
    if (field.IsKnown && field == _field)
    {
      return null;
    }

    _field = field;
    return Reset(BufferResetReason.Focus);
  }

  /// <summary>
  /// The focus moved between the grid and the editor of a cell in Excel, and the text goes on there (FR-68). Only the
  /// field is another one. The content stays, and so does the wait for a window after Print Screen (FR-66).
  /// </summary>
  /// <param name="field">The field that has the text now.</param>
  /// <returns>
  /// Null, or the reason if the content is forgotten: after the window for a screenshot only the same field continues.
  /// </returns>
  public BufferResetReason? ContinueIn(FieldIdentity field)
  {
    if (IsWaitingForReturn)
    {
      return ChangeFocus(field);
    }

    _field = field;
    IsPhraseEnded = false;
    return null;
  }

  /// <summary>Hides the content: typed text must not reach a log (SEC-2).</summary>
  public override string ToString() => nameof(InputBuffer);

  private static bool IsInput(BufferResetReason reason) => reason is
    BufferResetReason.Navigation or BufferResetReason.Shortcut or BufferResetReason.OtherKey or BufferResetReason.Mouse;

  // The second variant of such a word is its previous text and not a new reading of the keys.
  private static bool IsReplaced(WordSlot word) => !word.PreviousText.IsEmpty;

  private void SetMark(int index, BoundaryMark mark)
  {
    _marks[index] = mark;
    _boundary[index] = mark.Text;
  }

  /// <summary>Updates what the boundary characters tell about the word after them.</summary>
  private void BeginWordAfterBoundary()
  {
    var last = _boundary[_boundaryLength - 1];
    var isJoined = true;
    foreach (var character in _boundary.AsSpan(0, _boundaryLength))
    {
      isJoined &= !char.IsWhiteSpace(character);
    }

    // Without a word the marks continue what stood before them: in "a/-b" after the deletion of a word behind the slash.
    var joinedLayout = _finished.Length > 0 ? _finished.Layout : _finished.Surroundings.JoinedLayout;
    _current.Start = WordStart.AfterBoundary;
    _current.Surroundings = new WordSurroundings(
      Before: char.IsWhiteSpace(last) ? KeyboardLayout.NoCharacter : last,
      JoinedLayout: isJoined ? joinedLayout : null);
  }

  private void ClearFinished()
  {
    _finished.Clear();
    Array.Clear(_marks);
    Array.Clear(_boundary);
    _boundaryLength = 0;
  }

  private void Forget(WordStart start)
  {
    ClearFinished();
    _current.Clear();
    _current.Start = start;
  }
}
