using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Tests.Correction;
using KeyboardSwitcher.Core.Tests.Layouts;

namespace KeyboardSwitcher.Core.Tests.Input;

public class InputBufferTests
{
  private const int WordCapacity = 128;
  private const int BoundaryCapacity = 64;

  private static readonly PhraseContext Russian = new(Language.Russian);
  private static readonly PhraseContext English = new(Language.English);

  private static readonly FieldIdentity Field = new(1, 2);
  private static readonly FieldIdentity OtherField = new(1, 3);
  private static readonly FieldIdentity Snipping = new(9);

  private readonly InputBuffer _buffer = new();

  [Fact]
  [Trait("Requirement", "FR-16")]
  public void TypeKey_KeysOfAWord_AreKeptWithTheirLayoutAndText()
  {
    Type("k.,k.");

    var word = _buffer.CurrentWord;
    Assert.Equal(TypedKeys.Of("k.,k."), word.Keys);
    Assert.Equal("k.,k.", word.Text);
    Assert.Equal(Language.English, word.Layout);
    Assert.False(word.IsMixed);
    Assert.True(word.IsTextKnown);
    Assert.Equal(WordChange.None, word.LastChange);
    Assert.True(word.PreviousText.IsEmpty);
    Assert.Equal("k.,k.", _buffer.LastWord.Text);
    Assert.True(_buffer.TextAfterLastWord.IsEmpty);
  }

  [Fact]
  [Trait("Requirement", "FR-5")]
  public void TypeKey_ForeignLayout_KeepsTheKeysAndTheirText()
  {
    foreach (var key in TypedKeys.Of("ghb"))
    {
      _buffer.TypeKey(key, 'ü', layout: null);
    }

    Assert.Equal(TypedKeys.Of("ghb"), _buffer.CurrentWord.Keys);
    Assert.Equal("üüü", _buffer.CurrentWord.Text);
    Assert.Null(_buffer.CurrentWord.Layout);

    // A second Pause brings the foreign text back.
    _buffer.TypeBoundary(' ', English);
    Replace("при", Language.Russian, WordChange.Manual);
    Assert.Null(_buffer.LastWord.PreviousLayout);
    Assert.Equal(Language.Russian, _buffer.CurrentWord.Phrase.Language);
    Replace("üüü", null, WordChange.Manual);
    Assert.Null(_buffer.LastWord.Layout);
    Assert.Equal(default, _buffer.CurrentWord.Phrase);
  }

  [Fact]
  [Trait("Requirement", "FR-60")]
  public void TypeKey_LayoutChangedInsideTheWord_KeepsOneWordWithBothLayouts()
  {
    Type("gh");
    Type("ив");

    var word = _buffer.CurrentWord;
    Assert.Equal("ghив", word.Text);
    Assert.True(word.IsMixed);
    Assert.Equal(Language.Russian, word.Layout);
    Assert.Equal([Language.English, Language.English, Language.Russian, Language.Russian], word.TypedLayouts.ToArray());

    Backspace(2);
    Assert.False(_buffer.CurrentWord.IsMixed);
    Assert.Equal(Language.English, _buffer.CurrentWord.Layout);
  }

  [Fact]
  [Trait("Requirement", "FR-60")]
  public void ReplaceLastWord_MixedWord_HasOneLayoutAndRemembersItsText()
  {
    Type("gh");
    Type("ив");

    Replace("прив", Language.Russian, WordChange.Manual);

    Assert.False(_buffer.CurrentWord.IsMixed);
    Assert.Equal("ghив", _buffer.CurrentWord.PreviousText);
    Assert.Equal([Language.English, Language.English, Language.Russian, Language.Russian], _buffer.CurrentWord.TypedLayouts.ToArray());
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  [Trait("Requirement", "FR-32")]
  public void TypeBoundary_AfterAWord_KeepsTheWordUntilTheNextOne()
  {
    Type("one");
    _buffer.TypeBoundary(',', English);
    _buffer.TypeBoundary(' ', Russian);
    _buffer.TypeBoundary(' ', Russian);

    Assert.True(_buffer.CurrentWord.IsEmpty);
    Assert.Equal("one", _buffer.LastWord.Text);
    Assert.Equal(",  ", _buffer.TextAfterLastWord);

    Type("t");
    Assert.Equal("t", _buffer.LastWord.Text);
    Assert.True(_buffer.TextAfterLastWord.IsEmpty);

    // The user goes back behind the boundary, so Pause means the finished word again.
    Backspace(1);
    Assert.Equal("one", _buffer.LastWord.Text);
    Assert.Equal(",  ", _buffer.TextAfterLastWord);
  }

  [Fact]
  [Trait("Requirement", "AL-6")]
  public void HasWordBefore_WordsMarksAndDeletions_TellsWhetherThePhraseHasBegun()
  {
    _buffer.TypeBoundary('(', default);
    Assert.False(_buffer.CurrentWord.HasWordBefore);

    Type("one");
    Assert.False(_buffer.CurrentWord.HasWordBefore);
    _buffer.TypeBoundary(' ', default);
    _buffer.TypeBoundary('(', default);
    Assert.True(_buffer.CurrentWord.HasWordBefore);

    // Back in the first word, and then forward again.
    Backspace(2);
    Assert.Equal("one", _buffer.CurrentWord.Text);
    Assert.False(_buffer.CurrentWord.HasWordBefore);
    _buffer.TypeBoundary(' ', default);
    Assert.True(_buffer.CurrentWord.HasWordBefore);

    _buffer.EndPhrase();
    Assert.False(_buffer.CurrentWord.HasWordBefore);
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void Reset_KeysAreMissing_MarksTheNextWordAsAPart()
  {
    Assert.Null(_buffer.Reset(BufferResetReason.OtherKey, WordStart.InsideText));
    Type("one");
    Assert.Equal(WordStart.InsideText, _buffer.CurrentWord.Start);

    _buffer.TypeBoundary(' ', English);
    Assert.Equal(WordStart.AfterBoundary, _buffer.CurrentWord.Start);
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  public void TypeBoundary_NoCharacter_Throws() =>
    Assert.Throws<ArgumentException>(() => _buffer.TypeBoundary(KeyboardLayout.NoCharacter, default));

  [Fact]
  [Trait("Requirement", "AL-3")]
  public void TypeBoundary_AfterAWord_KeepsThePhrase()
  {
    Type("one");
    Assert.Equal(default, _buffer.CurrentWord.Phrase);

    _buffer.TypeBoundary(' ', English);
    Type("два");
    Assert.Equal(English, _buffer.CurrentWord.Phrase);

    // The end of a sentence is not the end of a phrase: the marks look different in the wrong layout, and the next
    // sentence is usually in the same language.
    foreach (var mark in ".!? ")
    {
      _buffer.TypeBoundary(mark, Russian);
      Assert.Equal(Russian, _buffer.CurrentWord.Phrase);
    }
  }

  [Fact]
  [Trait("Requirement", "AL-3")]
  [Trait("Requirement", "FR-14")]
  public void EndPhrase_EnterOrTab_ForgetsTheTextAndBeginsAWord()
  {
    TypeText("one two");

    _buffer.EndPhrase();

    AssertNoText();
    Assert.Equal(WordStart.AfterBoundary, _buffer.CurrentWord.Start);

    // The line break itself is not known text.
    _buffer.Backspace();
    Assert.Equal(WordStart.AfterDeletion, _buffer.CurrentWord.Start);
  }

  [Theory]
  [InlineData("one", "---")]
  [InlineData("a one", "---")]
  [InlineData("a/b", "/-E")]
  [InlineData("a//b", "/-E")]
  [InlineData("a, /b", "/--")]
  [InlineData("a/ b", "---")]
  [InlineData("(see", "(--")]
  [InlineData("привет-мир", "--R")]
  [Trait("Requirement", "FR-17")]
  public void GetSurroundings_MarksBeforeAWord_AreGiven(string text, string expected)
  {
    TypeText(text);

    var surroundings = _buffer.CurrentWord.GetSurroundings();

    Assert.Equal(
      expected,
      $"{Show(surroundings.Before)}{Show(surroundings.After)}{surroundings.JoinedLayout?.ToString()[..1] ?? "-"}");

    static char Show(char character) => character == KeyboardLayout.NoCharacter ? '-' : character;
  }

  [Theory]
  [InlineData('_', '_')]
  [InlineData(' ', KeyboardLayout.NoCharacter)]
  [InlineData(KeyboardLayout.NoCharacter, KeyboardLayout.NoCharacter)]
  [Trait("Requirement", "FR-17")]
  public void GetSurroundings_KeyThatEndsTheWord_IsWhatFollows(char boundary, char expected)
  {
    Type("one");

    Assert.Equal(new WordSurroundings(After: expected), _buffer.CurrentWord.GetSurroundings(boundary));
  }

  [Fact]
  [Trait("Requirement", "FR-17")]
  public void GetSurroundings_WordBeforeWasReplaced_JoinsItsNewLayout()
  {
    Type("ghbdtn");
    _buffer.TypeBoundary('-', English);
    Assert.Equal(Language.English, _buffer.CurrentWord.GetSurroundings().JoinedLayout);

    Replace("привет", Language.Russian, WordChange.Manual);

    Assert.Equal(new WordSurroundings(Before: '-', JoinedLayout: Language.Russian), _buffer.CurrentWord.GetSurroundings());
  }

  [Fact]
  [Trait("Requirement", "FR-17")]
  [Trait("Requirement", "FR-60")]
  public void GetSurroundings_AfterBackspace_ShowWhatIsLeft()
  {
    TypeText("a/b/");
    Backspace(2);

    // The place behind "a/" is still known, although the word "a" is not.
    Assert.Equal(new WordSurroundings(Before: '/', JoinedLayout: Language.English), _buffer.CurrentWord.GetSurroundings());
    Assert.Equal(WordStart.AfterBoundary, _buffer.CurrentWord.Start);

    TypeText("-");
    Assert.Equal(new WordSurroundings(Before: '-', JoinedLayout: Language.English), _buffer.CurrentWord.GetSurroundings());

    TypeText(" /");
    Backspace(1);
    Assert.Equal(default, _buffer.CurrentWord.GetSurroundings());
  }

  [Fact]
  [Trait("Requirement", "FR-60")]
  public void Backspace_InsideAWord_RemovesTheLastKey()
  {
    Type("one");

    _buffer.Backspace();

    Assert.Equal("on", _buffer.CurrentWord.Text);
    Assert.Equal(TypedKeys.Of("on"), _buffer.CurrentWord.Keys);
  }

  [Fact]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "FR-18")]
  public void Backspace_OverTheBoundary_ContinuesTheWordWithItsHistory()
  {
    TypeText("one ghbdtn");
    Replace("привет", Language.Russian, WordChange.Automatic);
    _buffer.TypeBoundary('!', Russian);
    _buffer.TypeBoundary(' ', Russian);
    Replace("ghbdtn", Language.English, WordChange.Undone);
    Assert.Equal(English, _buffer.CurrentWord.Phrase);

    Backspace(1);
    Assert.True(_buffer.CurrentWord.IsEmpty);
    Assert.Equal('!', _buffer.CurrentWord.GetSurroundings().Before);
    Backspace(1);

    var word = _buffer.CurrentWord;
    Assert.Equal("ghbdtn", word.Text);
    Assert.Equal(WordChange.Undone, word.LastChange);
    Assert.Equal("привет", word.PreviousText);
    Assert.Equal(Language.English, word.Layout);
    Assert.Equal(English, word.Phrase);
    Assert.Equal(WordStart.AfterBoundary, word.Start);

    Type("s");
    Assert.Equal("ghbdtns", _buffer.CurrentWord.Text);
    Assert.Equal("ghbdtns", _buffer.LastWord.Text);
  }

  [Fact]
  [Trait("Requirement", "FR-60")]
  public void Backspace_AfterACorrection_ShortensBothVariants()
  {
    Type("ghbd");
    Replace("прив", Language.Russian, WordChange.Automatic);
    Type("ет");

    Backspace(3);
    Type("d");

    var word = _buffer.CurrentWord;
    Assert.Equal("приd", word.Text);
    Assert.Equal("ghb", word.PreviousText);
    Assert.True(word.IsMixed);
    Assert.Equal(WordChange.Automatic, word.LastChange);
  }

  [Fact]
  [Trait("Requirement", "FR-18")]
  [Trait("Requirement", "FR-60")]
  public void Backspace_WholeWord_ForgetsItsHistory()
  {
    TypeText("one gh");
    Replace("пр", Language.Russian, WordChange.Undone);

    Backspace(2);

    Assert.True(_buffer.CurrentWord.IsEmpty);
    Assert.Equal(WordChange.None, _buffer.CurrentWord.LastChange);
    Assert.Null(_buffer.CurrentWord.PreviousLayout);
    Assert.Equal(WordStart.AfterBoundary, _buffer.CurrentWord.Start);
    Assert.Equal(English, _buffer.CurrentWord.Phrase);
  }

  [Fact]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "AL-4")]
  public void Backspace_NothingKnownBeforeTheCursor_PutsTheNextWordAfterADeletion()
  {
    Type("on");
    Assert.Equal(WordStart.Unknown, _buffer.CurrentWord.Start);

    // Exactly the known text is deleted.
    Backspace(2);
    Assert.Equal(WordStart.Unknown, _buffer.CurrentWord.Start);

    Backspace(1);
    Type("e");
    Assert.Equal(WordStart.AfterDeletion, _buffer.CurrentWord.Start);

    // Again more than the known text.
    Backspace(3);
    Assert.Equal(WordStart.AfterDeletion, _buffer.CurrentWord.Start);

    TypeText("one two");
    Assert.Equal(WordStart.AfterBoundary, _buffer.CurrentWord.Start);
  }

  [Theory]
  [InlineData("", 1)]
  [InlineData("", 5)]
  [InlineData("on", 1)]
  [InlineData("on", 5)]
  [InlineData("on ", 2)]
  [InlineData(" ", 5)]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "AL-4")]
  public void Backspace_KeysOfTheWordAreMissing_KeepsTheNextWordInsideText(string typedAfter, int deleted)
  {
    _buffer.Reset(BufferResetReason.OtherKey, WordStart.InsideText);
    TypeText(typedAfter);

    Backspace(deleted);

    Assert.Equal(WordStart.InsideText, _buffer.CurrentWord.Start);
  }

  [Fact]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "AL-4")]
  public void Backspace_AfterADeadKey_ForgetsTheText()
  {
    Type("on");
    _buffer.TypeKey(new KeyStroke(new PhysicalKey(0x28)), KeyboardLayout.NoCharacter, layout: null);
    Assert.False(_buffer.CurrentWord.IsTextKnown);

    _buffer.Backspace();

    AssertNoText();
    Assert.Equal(WordStart.InsideText, _buffer.CurrentWord.Start);
  }

  [Fact]
  [Trait("Requirement", "FR-30")]
  [Trait("Requirement", "FR-31")]
  public void ReplaceLastWord_WithItsPreviousText_ChangesTheVariantsBackAndForth()
  {
    // The text on the screen is no reading of the keys, because the letter case was corrected.
    TypeText("one пРИВЕТ ");
    Replace("Привет", Language.Russian, WordChange.Automatic);

    _buffer.ReplaceLastWord(
      _buffer.LastWord.PreviousText, _buffer.LastWord.PreviousLayout, WordChange.Undone, StandardLayouts.Both);
    Assert.Equal("пРИВЕТ", _buffer.LastWord.Text);
    Assert.Equal("Привет", _buffer.LastWord.PreviousText);

    _buffer.ReplaceLastWord(
      _buffer.LastWord.PreviousText, _buffer.LastWord.PreviousLayout, WordChange.Manual, StandardLayouts.Both);
    Assert.Equal("Привет", _buffer.LastWord.Text);
    Assert.Equal("пРИВЕТ", _buffer.LastWord.PreviousText);
    Assert.Equal(WordChange.Manual, _buffer.LastWord.LastChange);
    Assert.Equal(TypedKeys.Of("пРИВЕТ"), _buffer.LastWord.Keys);
    Assert.Equal(" ", _buffer.TextAfterLastWord);
  }

  [Fact]
  [Trait("Requirement", "FR-30")]
  public void ReplaceLastWord_UserTypesOn_PreviousTextCoversTheReplacedKeys()
  {
    Type("ghbd");
    Replace("прив", Language.Russian, WordChange.Automatic);

    Type("ет");

    var word = _buffer.CurrentWord;
    Assert.Equal("привет", word.Text);
    Assert.False(word.IsMixed);
    Assert.Equal("ghbd", word.PreviousText);
    Assert.Equal(Language.English, word.PreviousLayout);
  }

  [Fact]
  [Trait("Requirement", "SEC-3")]
  public void ReplaceLastWord_WrongLength_ThrowsWithoutTheText()
  {
    Type("hidden");

    var exception = Assert.Throws<ArgumentException>(() => Replace("secrets", Language.English, WordChange.Manual));

    Assert.DoesNotContain("secret", exception.ToString(), StringComparison.Ordinal);
    Assert.DoesNotContain("hidden", exception.ToString(), StringComparison.Ordinal);
  }

  [Theory]
  [InlineData(BufferResetReason.Navigation)]
  [InlineData(BufferResetReason.Shortcut)]
  [InlineData(BufferResetReason.OtherKey)]
  [InlineData(BufferResetReason.Mouse)]
  [InlineData(BufferResetReason.Focus)]
  [InlineData(BufferResetReason.PasswordField)]
  [InlineData(BufferResetReason.ReplacementFailed)]
  [InlineData(BufferResetReason.SessionLock)]
  [InlineData(BufferResetReason.LayoutsChanged)]
  [InlineData(BufferResetReason.Failure)]
  [Trait("Requirement", "FR-61")]
  [Trait("Requirement", "FR-62")]
  [Trait("Requirement", "FR-63")]
  [Trait("Requirement", "SEC-4")]
  [Trait("Requirement", "SEC-5")]
  public void Reset_AnyReason_ForgetsEverythingAndReturnsTheReason(BufferResetReason reason)
  {
    TypeText("one two");

    Assert.Equal(reason, _buffer.Reset(reason));

    AssertNoText();
    Assert.Equal(WordStart.Unknown, _buffer.CurrentWord.Start);
    Assert.Null(_buffer.Reset(reason));
  }

  [Fact]
  [Trait("Requirement", "SEC-2")]
  public void Reset_AfterTyping_OverwritesTheMemory()
  {
    // The views show the memory of the buffer itself, so they show also what a reset leaves there.
    TypeText("one ");
    var finishedKeys = _buffer.LastWord.Keys;
    var finishedText = _buffer.LastWord.Text;
    var boundary = _buffer.TextAfterLastWord;
    Type("ghbdtn");
    Replace("привет", Language.Russian, WordChange.Automatic);
    var keys = _buffer.CurrentWord.Keys;
    var layouts = _buffer.CurrentWord.TypedLayouts;
    var text = _buffer.CurrentWord.Text;
    var previous = _buffer.CurrentWord.PreviousText;
    Assert.Equal("one привет", $"{finishedText}{boundary}{text}");

    _buffer.Reset(BufferResetReason.Mouse);

    AssertDefault(keys);
    AssertDefault(layouts);
    AssertDefault(text);
    AssertDefault(previous);
    AssertDefault(finishedKeys);
    AssertDefault(finishedText);
    AssertDefault(boundary);
  }

  [Fact]
  [Trait("Requirement", "SEC-2")]
  public void TypeBoundary_AfterTheNextWord_OverwritesTheOldWord()
  {
    TypeText("one ");
    var old = _buffer.LastWord.Text;

    TypeText("t ");

    Assert.Equal("t\0\0", new string(_buffer.LastWord.Text) + new string(old[1..]));
    Assert.DoesNotContain("one", new string(old), StringComparison.Ordinal);
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  [Trait("Requirement", "FR-64")]
  public void ChangeFocus_AnotherField_Resets(bool isSnippingWindow)
  {
    // Without Print Screen the window for a screenshot is a window like any other.
    _buffer.ChangeFocus(Field);
    TypeText("one two");

    Assert.Equal(BufferResetReason.Focus, _buffer.ChangeFocus(OtherField, isSnippingWindow));

    AssertNoText();
    Assert.False(_buffer.IsWaitingForReturn);
  }

  [Fact]
  [Trait("Requirement", "FR-64")]
  public void ChangeFocus_SameField_ChangesNothing()
  {
    _buffer.ChangeFocus(Field);
    TypeText("one two");

    Assert.Null(_buffer.ChangeFocus(new FieldIdentity(1, 2)));

    Assert.Equal("two", _buffer.CurrentWord.Text);
  }

  [Fact]
  [Trait("Requirement", "FR-64")]
  [Trait("Requirement", "AL-4")]
  public void ChangeFocus_UnknownField_IsAlwaysAnotherOne()
  {
    _buffer.ChangeFocus(default);
    Type("one");

    Assert.Equal(BufferResetReason.Focus, _buffer.ChangeFocus(default));
  }

  [Fact]
  [Trait("Requirement", "FR-68")]
  public void ContinueIn_EditorOfTheCell_KeepsTheContentAndKnowsTheNewField()
  {
    _buffer.ChangeFocus(Field);
    TypeText("one two");

    Assert.Null(_buffer.ContinueIn(OtherField));
    Assert.Null(_buffer.ChangeFocus(OtherField));

    Assert.Equal(English, _buffer.CurrentWord.Phrase);
    Assert.Equal("two", _buffer.CurrentWord.Text);
    Assert.Equal(BufferResetReason.Focus, _buffer.ChangeFocus(Field));
    AssertNoText();
  }

  [Fact]
  [Trait("Requirement", "FR-67")]
  [Trait("Requirement", "FR-68")]
  public void ContinueIn_AfterPrintScreen_StillWaitsForTheWindow()
  {
    _buffer.ChangeFocus(Field);
    TypeText("one");
    _buffer.PressPrintScreen();

    _buffer.ContinueIn(OtherField);
    Assert.Null(_buffer.ChangeFocus(Snipping, isSnippingWindow: true));
    Assert.True(_buffer.IsWaitingForReturn);

    // Only the same field gets its text back.
    Assert.Equal(BufferResetReason.Focus, _buffer.ContinueIn(Field));
    Assert.False(_buffer.IsWaitingForReturn);
    AssertNoText();
  }

  [Fact]
  [Trait("Requirement", "FR-68")]
  public void IsPhraseEnded_EnterOrTab_IsTrueUntilTheFocusMovesOrTheContentIsReset()
  {
    _buffer.ChangeFocus(Field);
    Assert.False(_buffer.IsPhraseEnded);

    _buffer.EndPhrase();
    Type("one");
    _buffer.ChangeFocus(Field);
    Assert.True(_buffer.IsPhraseEnded);
    _buffer.ContinueIn(OtherField);
    Assert.False(_buffer.IsPhraseEnded);

    _buffer.EndPhrase();
    _buffer.ChangeFocus(Field);
    Assert.False(_buffer.IsPhraseEnded);

    _buffer.EndPhrase();
    _buffer.Reset(BufferResetReason.Navigation);
    Assert.False(_buffer.IsPhraseEnded);
  }

  [Fact]
  [Trait("Requirement", "FR-66")]
  public void PressPrintScreen_WithoutAWindow_KeepsTheContentAndTheOtherResets()
  {
    _buffer.ChangeFocus(Field);
    TypeText("one two");

    _buffer.PressPrintScreen();
    Type("s");

    Assert.Equal("twos", _buffer.CurrentWord.Text);
    Assert.Equal(BufferResetReason.Mouse, _buffer.Reset(BufferResetReason.Mouse));
  }

  [Fact]
  [Trait("Requirement", "FR-67")]
  public void ChangeFocus_SnippingWindowAndBack_KeepsTheContent()
  {
    OpenSnippingWindow();
    Assert.True(_buffer.IsWaitingForReturn);

    // Everything that the user does in the window.
    TypeText("text ");
    _buffer.Backspace();
    _buffer.EndPhrase();
    _buffer.PressPrintScreen();
    Assert.Null(_buffer.Reset(BufferResetReason.Mouse));
    Assert.Null(_buffer.Reset(BufferResetReason.OtherKey));
    Assert.Null(_buffer.Reset(BufferResetReason.Navigation));
    Assert.Null(_buffer.Reset(BufferResetReason.Shortcut));
    Assert.Null(_buffer.ChangeFocus(new FieldIdentity(10), isSnippingWindow: true));

    Assert.Null(_buffer.ChangeFocus(Field));

    Assert.False(_buffer.IsWaitingForReturn);
    Assert.Equal("two", _buffer.CurrentWord.Text);
    Assert.Equal(English, _buffer.CurrentWord.Phrase);
    Type("s");
    Assert.Equal("twos", _buffer.CurrentWord.Text);

    // The next visit needs another Print Screen.
    Assert.Equal(BufferResetReason.Focus, _buffer.ChangeFocus(Snipping, isSnippingWindow: true));
  }

  [Fact]
  [Trait("Requirement", "FR-67")]
  public void ChangeFocus_SnippingWindowAndAnotherField_Resets()
  {
    OpenSnippingWindow();

    Assert.Equal(BufferResetReason.Focus, _buffer.ChangeFocus(OtherField));

    AssertNoText();
    Assert.False(_buffer.IsWaitingForReturn);
  }

  [Fact]
  [Trait("Requirement", "FR-67")]
  [Trait("Requirement", "SEC-5")]
  public void Reset_LockScreenDuringAScreenshot_Resets()
  {
    OpenSnippingWindow();

    Assert.Equal(BufferResetReason.SessionLock, _buffer.Reset(BufferResetReason.SessionLock));

    Assert.Null(_buffer.ChangeFocus(Field));
    AssertNoText();
  }

  [Fact]
  [Trait("Requirement", "FR-67")]
  public void Reset_AfterPrintScreen_EndsTheWaitForTheWindow()
  {
    _buffer.ChangeFocus(Field);
    _buffer.PressPrintScreen();
    _buffer.Reset(BufferResetReason.Shortcut);
    Type("one");

    Assert.Equal(BufferResetReason.Focus, _buffer.ChangeFocus(Snipping, isSnippingWindow: true));
  }

  [Fact]
  [Trait("Requirement", "AL-4")]
  public void TypeKey_WordLongerThanTheLimit_IsForgottenUntilTheNextBoundary()
  {
    TypeText("one ");
    Type(new string('a', WordCapacity));
    Assert.Equal(WordCapacity, _buffer.CurrentWord.Length);
    var key = TypedKeys.Of("a")[0];

    Assert.Equal(BufferResetReason.Overflow, _buffer.TypeKey(key, 'a', Language.English));
    Assert.Null(_buffer.TypeKey(key, 'a', Language.English));
    _buffer.Backspace();
    Assert.True(_buffer.LastWord.IsEmpty);

    _buffer.TypeBoundary('/', English);
    Assert.True(_buffer.LastWord.IsEmpty);
    _buffer.Backspace();
    Type("a");
    Assert.True(_buffer.LastWord.IsEmpty);

    TypeText("/two");
    Assert.Equal("two", _buffer.CurrentWord.Text);
    Assert.Equal(WordStart.AfterBoundary, _buffer.CurrentWord.Start);
    Assert.Equal(English, _buffer.CurrentWord.Phrase);
  }

  [Fact]
  [Trait("Requirement", "FR-32")]
  public void TypeBoundary_MoreThanTheLimit_ForgetsOnlyTheFinishedWord()
  {
    Type("one");
    for (var i = 0; i < BoundaryCapacity; i++)
    {
      Assert.Null(_buffer.TypeBoundary('-', English));
    }

    Assert.Equal("one", _buffer.LastWord.Text);

    Assert.Equal(BufferResetReason.Overflow, _buffer.TypeBoundary('-', English));
    Assert.True(_buffer.LastWord.IsEmpty);
    Assert.Equal(English, _buffer.CurrentWord.Phrase);
    Assert.Equal('-', _buffer.CurrentWord.GetSurroundings().Before);

    // Nothing is left that could be forgotten.
    for (var i = 0; i < 2 * BoundaryCapacity; i++)
    {
      Assert.Null(_buffer.TypeBoundary('-', English));
    }
  }

  [Fact]
  [Trait("Requirement", "NFR-2")]
  public void Buffer_AllOperations_AllocateNothing()
  {
    var keys = TypedKeys.Of("ghbdtn");

    Allocations.AssertNone(() =>
    {
      foreach (var key in keys)
      {
        _buffer.TypeKey(key, 'a', Language.English);
      }

      _buffer.TypeBoundary('-', _buffer.CurrentWord.Phrase);
      _buffer.ReplaceLastWord("привет", Language.Russian, WordChange.Automatic, StandardLayouts.Both);
      _buffer.CurrentWord.GetSurroundings();
      _buffer.Backspace();
      _buffer.Backspace();
      _buffer.TypeBoundary(' ', English);
      _buffer.PressPrintScreen();
      _buffer.ChangeFocus(Snipping, isSnippingWindow: true);
      _buffer.ChangeFocus(Field);
      _buffer.EndPhrase();
      _buffer.Reset(BufferResetReason.Mouse);
    });
  }

  [Fact]
  [Trait("Requirement", "SEC-2")]
  public void ToString_WithTypedText_ShowsOnlyTheTypeName()
  {
    TypeText("one/two");

    Assert.Equal(nameof(InputBuffer), _buffer.ToString());
    Assert.Equal(nameof(BufferedWord), _buffer.CurrentWord.ToString());
    Assert.Equal(nameof(WordSurroundings), _buffer.CurrentWord.GetSurroundings().ToString());
  }

  private static void AssertDefault<T>(ReadOnlySpan<T> memory)
  {
    Assert.False(memory.IsEmpty);
    Assert.All(memory.ToArray(), item => Assert.Equal(default, item));
  }

  private void AssertNoText()
  {
    Assert.True(_buffer.CurrentWord.IsEmpty);
    Assert.True(_buffer.LastWord.IsEmpty);
    Assert.True(_buffer.TextAfterLastWord.IsEmpty);
    Assert.Equal(default, _buffer.CurrentWord.Phrase);
    Assert.Equal(default, _buffer.CurrentWord.GetSurroundings());
  }

  private void OpenSnippingWindow()
  {
    _buffer.ChangeFocus(Field);
    TypeText("one two");
    _buffer.PressPrintScreen();
    Assert.Null(_buffer.ChangeFocus(Snipping, isSnippingWindow: true));
  }

  private void Replace(string text, Language? layout, WordChange change) =>
    _buffer.ReplaceLastWord(text, layout, change, StandardLayouts.Both);

  private void Backspace(int count)
  {
    for (var i = 0; i < count; i++)
    {
      _buffer.Backspace();
    }
  }

  /// <summary>Types keys of one word in the layout of its letters.</summary>
  private void Type(string word)
  {
    foreach (var (index, key) in TypedKeys.Of(word).Index())
    {
      _buffer.TypeKey(key, word[index], TypedKeys.LanguageOf(word));
    }
  }

  /// <summary>Types words and boundaries. The layout is the one of the letters since the last boundary.</summary>
  private void TypeText(string text)
  {
    for (var i = 0; i < text.Length; i++)
    {
      var end = i;
      while (end < text.Length && char.IsLetter(text[end]))
      {
        end++;
      }

      Type(text[i..end]);
      if (end < text.Length)
      {
        var phrase = end == i ? default : new PhraseContext(TypedKeys.LanguageOf(text[i..end]));
        _buffer.TypeBoundary(text[end], phrase);
      }

      i = end;
    }
  }
}
