using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>
/// Turns every key event into a decision: pass it, hold it, or hold it and start a correction. It knows no Windows API
/// and belongs to the input thread, so it has no locks.
/// </summary>
/// <remarks>
/// <code>
/// idle         a correction starts ............ replacing
/// replacing    the text is replaced ........... decide on the held keys
/// replaying    the held keys are sent ......... decide on the keys that arrived meanwhile
///
/// decide       no key is held ................. idle, in the same step
///              only keys to pass .............. replaying
///              the next correction starts ..... replacing; the keys after it stay held
///              the worker is late ............. send them directly, then idle
/// </code>
/// <para>
/// A key that is pressed outside the idle state is only stored. The engine decides on it when its turn comes, because
/// only then are the layout and the text before it known, and because a failed replacement then needs no way back. Every
/// key is decided once, live or from the queue.
/// </para>
/// <para>
/// The key that triggers a correction is held too and is the first one in the queue. It must not be passed: the
/// correction would race it to the program. So the buffer always equals the text on the screen, and it changes only when
/// a replacement is reported as done.
/// </para>
/// <para>
/// After every call the owner of the message loop reads <see cref="TimeToDeadline"/> and arranges a timer for
/// <see cref="CheckTime"/>. After an exception from any method it calls <see cref="Recover"/>.
/// </para>
/// </remarks>
public sealed class CorrectionEngine
{
  /// <summary>The longest time that keys are held for one request (NFR-6).</summary>
  public static readonly TimeSpan TimeLimit = TimeSpan.FromMilliseconds(500);

  private readonly ICorrectionCommands _commands;
  private readonly ICorrectionEvents _events;
  private readonly TimeProvider _time;

  private readonly InputBuffer _buffer = new();
  private readonly HeldKeys _held = new();
  private readonly SwallowedKeys _swallowed = new();
  private readonly UndoCounter _undoCounter = new();

  private EngineConfiguration _configuration;
  private ApplicationBehavior _behavior = ApplicationBehavior.Standard;
  private FocusSnapshot _focus = FocusSnapshot.Unknown;
  private ActiveLayout _layout;
  private long _layoutKnownAt = long.MinValue;
  private bool _isCapsLockOn;

  // The request that holds the keys. A replay has no correction.
  private InputRequest? _request;
  private long _requestedAt;
  private PendingCorrection? _correction;
  private bool _isReleasing;

  // The grid of Excel has the focus, and its cell got letters that the buffer has forgotten (FR-68).
  private bool _isCellBegun;

  // The word that was undone before its end. It is counted when it is complete.
  private bool _isUndoUncounted;

  // The number of the last question about the cursor.
  private long _cursorQuestion;

  /// <summary>Creates the engine. It does nothing until the first focus is reported.</summary>
  public CorrectionEngine(
    EngineConfiguration configuration,
    ICorrectionCommands commands,
    ICorrectionEvents events,
    TimeProvider time)
  {
    ArgumentNullException.ThrowIfNull(configuration);
    ArgumentNullException.ThrowIfNull(commands);
    ArgumentNullException.ThrowIfNull(events);
    ArgumentNullException.ThrowIfNull(time);

    _configuration = configuration;
    _commands = commands;
    _events = events;
    _time = time;
    Obstacles = FindObstacles();
  }

  private enum KeyStep
  {
    Pass,
    Swallow,

    /// <summary>A correction has started, and the key is its trigger.</summary>
    Start,

    /// <summary>A correction has to start, but keys before this one are not sent yet. Nothing was changed.</summary>
    Wait,
  }

  /// <summary>Why automatic correction does nothing now (FR-71).</summary>
  public AutoCorrectionObstacles Obstacles { get; private set; }

  /// <summary>The time until <see cref="CheckTime"/> has to be called, or null if nothing is late.</summary>
  public TimeSpan? TimeToDeadline
  {
    get
    {
      if (_request is null)
      {
        return null;
      }

      var rest = TimeLimit - _time.GetElapsedTime(_requestedAt);
      return rest > TimeSpan.Zero ? rest : TimeSpan.Zero;
    }
  }

  /// <summary>
  /// Whether the next key event will be held, unless the time limit is over. Windows does not know about held keys, so
  /// meanwhile its state of the keyboard is not the state of the user's fingers.
  /// </summary>
  public bool IsHolding => _request is not null || _isReleasing;

  // Without an answer about the field, keys are not even stored (SEC-4).
  private bool IsWatching =>
    _focus.State == FieldState.Text
    && _behavior.Mode != ApplicationMode.Off
    && _configuration.Layouts is not null
    && !_buffer.IsWaitingForReturn;

  // Nothing is known about the text before the cursor except that something was deleted there.
  private bool IsAfterUnknownDeletion =>
    _buffer.IsEmpty && _buffer.CurrentWord.Start == WordStart.AfterDeletion;

  /// <summary>Decides on a key event of the user. It allocates nothing unless a correction starts.</summary>
  public KeyAction ProcessKey(KeyEvent key)
  {
    CheckTime();
    if (IsHolding)
    {
      _held.Add(key);
      return KeyAction.Hold;
    }

    _isCapsLockOn = key.IsCapsLockOn;
    var step = Handle(key, mayCorrect: true, mayStart: true);
    if (step == KeyStep.Start)
    {
      _held.Add(key);
    }

    return step == KeyStep.Pass ? KeyAction.Pass : KeyAction.Hold;
  }

  /// <summary>Replaces the settings, the layouts and the data (FR-84).</summary>
  public void Configure(EngineConfiguration configuration)
  {
    ArgumentNullException.ThrowIfNull(configuration);

    var areLayoutsChanged = configuration.Layouts != _configuration.Layouts;
    _configuration = configuration;
    _behavior = configuration.Settings.Applications.GetBehavior(_focus.ProcessName);
    if (areLayoutsChanged)
    {
      Report(_buffer.Reset(BufferResetReason.LayoutsChanged));
      Interrupt();
    }

    UpdateObstacles();
  }

  /// <summary>
  /// The focus moved, or more is known about the same field (FR-64, FR-67). Between the grid and the editor of a cell in
  /// Excel the text can go on (FR-68).
  /// </summary>
  /// <param name="focus">The focus.</param>
  /// <param name="observedAt">
  /// The timestamp of the <see cref="TimeProvider"/> directly before the layout was read, see <see cref="ChangeLayout"/>.
  /// </param>
  public void ChangeFocus(FocusSnapshot focus, long observedAt)
  {
    ArgumentNullException.ThrowIfNull(focus);

    var isSameField = focus.Field != default && focus.Field == _focus.Field;
    var isCellMove = IsCellMove(_focus.Cell, focus.Cell);
    var isTextContinued = isCellMove && IsTextContinued(isToEditor: focus.Cell is { IsEditor: true });

    // The answer tells that the field is another one than assumed. The keys before the answer went there, too, so the
    // next key can be inside a word (AL-4). After a deletion of unknown text it is not certain either what is left.
    var isStartUncertain = _buffer.CurrentWord.Start is WordStart.InsideText or WordStart.AfterDeletion;
    var areKeysMissing = !isSameField
      && _focus.State == FieldState.Unknown
      && focus.State == FieldState.Text
      && (focus.Field.Window == _focus.Field.Window || isCellMove)
      && isStartUncertain;

    // Escape, an arrow and a click empty the buffer before they close the editor. Letters that are there nevertheless
    // came after them. The program forgets them, but they are in the next cell already, whose editor opens now.
    var isCellBegun = isCellMove && !isTextContinued && !_buffer.IsEmpty;
    areKeysMissing |= isCellBegun
      || (_isCellBegun && isCellMove && !isTextContinued && isStartUncertain);
    if (!isSameField)
    {
      _isCellBegun = isCellBegun;
    }

    _focus = focus;
    _behavior = _configuration.Settings.Applications.GetBehavior(focus.ProcessName);

    // A layout belongs to the thread of a window. Both windows of a cell have the same one, so an old reading is as wrong
    // there as in the same field.
    if ((!isSameField && !isCellMove) || observedAt >= _layoutKnownAt)
    {
      _layout = focus.Layout;
      _layoutKnownAt = observedAt;
    }

    Report(isTextContinued
      ? _buffer.ContinueIn(focus.Field)
      : _buffer.ChangeFocus(focus.Field, focus.IsSnippingWindow));
    if (areKeysMissing)
    {
      Report(_buffer.Reset(BufferResetReason.Focus, WordStart.InsideText));
    }

    if (focus.State == FieldState.Password)
    {
      Report(_buffer.Reset(BufferResetReason.PasswordField));
    }

    if ((!isSameField && !isTextContinued) || focus.State is FieldState.Password or FieldState.Elevated)
    {
      Interrupt();
    }

    UpdateObstacles();
  }

  /// <summary>Reports the layout of the focused window.</summary>
  /// <param name="layout">The layout.</param>
  /// <param name="observedAt">
  /// The timestamp of the <see cref="TimeProvider"/> directly before the layout was read. A reading that is older than a
  /// change by the engine is ignored, so the caller reports every reading and not only changes.
  /// </param>
  public void ChangeLayout(ActiveLayout layout, long observedAt)
  {
    if (observedAt >= _layoutKnownAt)
    {
      _layout = layout;
      _layoutKnownAt = observedAt;
      UpdateObstacles();
    }
  }

  /// <summary>
  /// The window for a screenshot while it has the focus, else null. Its clicks do not count (FR-67), but the click with
  /// which the user leaves it for the text does: it can move the cursor there.
  /// </summary>
  public long? SnippingWindow => _buffer.IsWaitingForReturn ? _focus.Field.Window : null;

  /// <summary>A mouse button was pressed (FR-63).</summary>
  /// <param name="isInSnippingWindow">Whether the click belongs to <see cref="SnippingWindow"/>.</param>
  public void ClickMouse(bool isInSnippingWindow = false)
  {
    if (_buffer.IsWaitingForReturn && !isInSnippingWindow)
    {
      // The report of the new focus can come later than the click.
      Report(_buffer.Reset(BufferResetReason.Focus));
    }
    else if (!_buffer.IsWaitingForReturn)
    {
      Report(_buffer.Reset(BufferResetReason.Mouse));
      Interrupt();
    }
  }

  /// <summary>
  /// Another program typed a character that belongs to no key. Such input cannot be held, because a key event has no
  /// place for the character, so it has reached the program already.
  /// </summary>
  public void ReceiveForeignText()
  {
    if (!_buffer.IsWaitingForReturn)
    {
      // The next keys can continue the word of the other program (AL-4).
      Report(_buffer.Reset(BufferResetReason.OtherKey, WordStart.InsideText));
      Interrupt();
    }
  }

  /// <summary>
  /// Tells what stands before the cursor after a deletion of unknown text, so that a short word can be corrected in a
  /// field that the user has cleared (FR-60).
  /// </summary>
  /// <param name="question">The number from <see cref="ICorrectionCommands.AskAboutCursor"/>.</param>
  /// <param name="place">The answer.</param>
  public void LearnCursorPlace(long question, CursorPlace place)
  {
    // A key, a click or another field after the question makes the answer old. Each of them changes the buffer.
    if (question == _cursorQuestion && !IsHolding && IsAfterUnknownDeletion && place != CursorPlace.Unknown)
    {
      _buffer.BeginWholeWord(isPhraseStart: place == CursorPlace.LineStart);
    }
  }

  /// <summary>The lock screen or the secure desktop was shown, or it was left (SEC-5).</summary>
  public void LockSession()
  {
    Report(_buffer.Reset(BufferResetReason.SessionLock));
    Interrupt();
  }

  /// <summary>
  /// The worker finished a request. A request that the engine has given up is ignored, so a late answer does no harm.
  /// </summary>
  /// <param name="request">The request.</param>
  /// <param name="outcome">How it ended.</param>
  /// <param name="selectionLayout">The layout of the new text, after a <see cref="SelectionRequest"/> only.</param>
  public void Complete(InputRequest request, InputOutcome outcome, Language? selectionLayout = null)
  {
    ArgumentNullException.ThrowIfNull(request);
    if (request != _request)
    {
      return;
    }

    if (_correction is { } correction)
    {
      correction.TextLayout ??= selectionLayout;
      Finish(correction, outcome, isTextSent: IsTextSent(outcome), isWorkerLate: false);
      return;
    }

    _request = null;
    if (outcome != InputOutcome.Completed)
    {
      Report(_buffer.Reset(BufferResetReason.ReplacementFailed, WordStart.InsideText));
    }

    SendHeldKeys(mayCorrect: true, isWorkerLate: false);
  }

  /// <summary>Gives a late request up and releases the held keys (NFR-6). Call it when the timer elapses.</summary>
  public void CheckTime()
  {
    if (_request is null || _time.GetElapsedTime(_requestedAt) < TimeLimit)
    {
      return;
    }

    var isSent = !_request.Abandon();
    if (_correction is { } correction)
    {
      Finish(correction, InputOutcome.TimedOut, isSent, isWorkerLate: true);
      return;
    }

    var keys = ((ReplayRequest)_request).Keys;
    _isReleasing = true;
    _request = null;
    if (!isSent)
    {
      _commands.Release(keys);
    }

    SendHeldKeys(mayCorrect: false, isWorkerLate: true);
  }

  /// <summary>
  /// Makes the engine usable again after an exception, or ends it: everything is forgotten except the settings, the
  /// focus and the layout.
  /// </summary>
  /// <returns>
  /// The key events that no program received, in their order. The caller sends them. If <see cref="ProcessKey"/> failed,
  /// its event is not among them and has to be passed on after them.
  /// </returns>
  public IReadOnlyList<KeyEvent> Recover()
  {
    var isNothingSent = _request?.Abandon() ?? false;
    var keys = new List<KeyEvent>(_held.Count);
    if (isNothingSent && _request is ReplayRequest replay)
    {
      keys.AddRange(replay.Keys.Span);
    }

    // The trigger was typed with the text, or it is a hotkey, which no program gets.
    var isTriggerDone = _correction is { } correction && _held.Count > 0 && (!isNothingSent || correction.IsByHotkey);
    for (var i = isTriggerDone ? 1 : 0; i < _held.Count; i++)
    {
      var key = _held[i];
      if (!_swallowed.Remove(key) || key.IsDown)
      {
        keys.Add(key);
      }
    }

    _held.RemoveFirst(_held.Count);
    _request = null;
    _correction = null;
    _isReleasing = false;
    _isUndoUncounted = false;
    Report(_buffer.Reset(BufferResetReason.Failure, WordStart.InsideText));
    return keys;
  }

  private static bool IsTextSent(InputOutcome outcome) =>
    outcome is InputOutcome.Completed or InputOutcome.LayoutNotChanged;

  /// <summary>Whether the focus moved between the grid and the editor of a cell in one window of Excel (FR-68).</summary>
  private static bool IsCellMove(CellPlace? from, CellPlace? to) =>
    from is { } old && to is { } place && old.Workbook == place.Workbook && old.IsEditor != place.IsEditor;

  private static bool Matches(KeyEvent key, Hotkey hotkey) =>
    key.VirtualKey == (int)hotkey.Key && key.Modifiers == hotkey.Modifiers;

  /// <summary>Whether the known text goes on after a move between the grid and the editor of a cell (FR-68).</summary>
  /// <param name="isToEditor">
  /// The editor opens with the text that was typed in the grid. The grid gets the focus back after Enter or Tab, and what
  /// was typed since then belongs to the next cell. If these keys trigger a correction, the program can get them before
  /// the engine learns that the correction is done.
  /// </param>
  private bool IsTextContinued(bool isToEditor) =>
    (isToEditor || _buffer.IsPhraseEnded || _correction is { IsByPhraseEnd: true })

    // Without a text it is a new field like any other: Backspace in the grid opens an empty editor.
    && (_correction is not null || !_buffer.IsEmpty);

  /// <summary>Decides on one key whose turn has come.</summary>
  /// <param name="key">The key.</param>
  /// <param name="mayCorrect">False after a failure: the keys only have to reach the program.</param>
  /// <param name="mayStart">Whether all keys before this one are sent.</param>
  private KeyStep Handle(KeyEvent key, bool mayCorrect, bool mayStart)
  {
    if (!key.IsDown)
    {
      return _swallowed.Remove(key) ? KeyStep.Swallow : KeyStep.Pass;
    }

    var step = HandlePress(key, mayCorrect, mayStart);
    if (step is KeyStep.Swallow or KeyStep.Start)
    {
      _swallowed.Add(key);
    }
    else if (step == KeyStep.Pass)
    {
      _swallowed.Remove(key);
    }

    return step;
  }

  /// <summary>The order of the questions is explained at <see cref="KeyClassifier"/>.</summary>
  private KeyStep HandlePress(KeyEvent key, bool mayCorrect, bool mayStart)
  {
    var keyClass = KeyClassifier.Classify(key.VirtualKey);
    if (keyClass == KeyClass.PrintScreen)
    {
      _buffer.PressPrintScreen();
      return KeyStep.Pass;
    }

    if (key is { VirtualKey: KeyClassifier.CapsLock, IsRepeat: false })
    {
      _isCapsLockOn = !_isCapsLockOn;
    }

    if (!IsWatching)
    {
      if (keyClass != KeyClass.Neutral)
      {
        Report(_buffer.Reset(BufferResetReason.OtherKey, WordStart.InsideText));
      }

      return KeyStep.Pass;
    }

    var hotkeys = _configuration.Settings.Hotkeys;
    var isWordHotkey = Matches(key, hotkeys.ConvertWord);
    if (isWordHotkey || (_behavior.IsSelectionHotkeyOn && Matches(key, hotkeys.ConvertSelection)))
    {
      // A held hotkey acts once. If its first press went to the program, for example in another mode, the rest does too.
      return key.IsRepeat ? (_swallowed.Contains(key) ? KeyStep.Swallow : KeyStep.Pass)
        : !mayCorrect ? KeyStep.Swallow
        : isWordHotkey ? ConvertWord(key, mayStart)
        : ConvertSelection(key, mayStart);
    }

    if (keyClass == KeyClass.Neutral)
    {
      return KeyStep.Pass;
    }

    var stroke = key.ToStroke(_isCapsLockOn);
    var character = keyClass == KeyClass.Text ? GetCharacter(stroke) : KeyboardLayout.NoCharacter;
    if (key.HasCommandModifier && !(key.IsAltGr && character != KeyboardLayout.NoCharacter))
    {
      Report(_buffer.Reset(BufferResetReason.Shortcut));
      return KeyStep.Pass;
    }

    switch (keyClass)
    {
      case KeyClass.Text when !IsWordBoundary(stroke, character):
        return ContinueWord(key, stroke, character, mayCorrect, mayStart);
      case KeyClass.Text or KeyClass.Enter or KeyClass.Tab:
        // Enter would run the changed command (FR-15).
        var isCommandEnd = keyClass == KeyClass.Enter && _behavior.IsTerminal;
        return EndWord(key, stroke, character, mayCorrect && !isCommandEnd, mayStart);
      case KeyClass.Backspace:
        _buffer.Backspace();
        if (IsAfterUnknownDeletion && _configuration.Settings.IsAutoCorrectionOn)
        {
          _commands.AskAboutCursor(++_cursorQuestion);
        }

        return KeyStep.Pass;
      default:
        var isNavigation = keyClass == KeyClass.Navigation;
        Report(_buffer.Reset(isNavigation ? BufferResetReason.Navigation : BufferResetReason.OtherKey));
        return KeyStep.Pass;
    }
  }

  private char GetCharacter(KeyStroke stroke)
  {
    var keys = _layout.Language is { } language ? _configuration.Layouts![language] : _layout.ForeignKeys;
    return keys?.GetCharacter(stroke) ?? KeyboardLayout.NoCharacter;
  }

  private bool IsWordBoundary(KeyStroke stroke, char character)
  {
    var layouts = _configuration.Layouts!;
    if (_layout.Language is { } language)
    {
      return layouts.IsWordBoundary(stroke, language);
    }

    // The word is read in the working layouts, so a mark ends it only if it is a letter in none of them.
    return char.IsWhiteSpace(character)
      || (char.IsPunctuation(character) && !layouts.Russian.IsLetter(stroke) && !layouts.English.IsLetter(stroke));
  }

  /// <summary>A key inside a word: corrects only if the word is already certain (FR-10).</summary>
  private KeyStep ContinueWord(KeyEvent key, KeyStroke stroke, char character, bool mayCorrect, bool mayStart)
  {
    var word = _buffer.CurrentWord;
    var length = word.Length + 1;

    // The layout can differ inside the word after a failed switch. Then the next chance is at the end of the word;
    // otherwise every letter would wait for the switch again.
    if (mayCorrect
      && _behavior.Mode == ApplicationMode.Normal
      && _layout.Language is { } active
      && length <= LanguageDetector.MaxKeys
      && character != KeyboardLayout.NoCharacter
      && (word.IsEmpty || (word.Layout == active && !word.IsMixed))
      && IsOpenForCorrection(word, key))
    {
      Span<KeyStroke> keys = stackalloc KeyStroke[length];
      word.Keys.CopyTo(keys);
      keys[^1] = stroke;
      Span<char> text = stackalloc char[length];
      var start = _time.GetTimestamp();
      var decision = Decide(keys, word, active, WordMoment.InsideWord, KeyboardLayout.NoCharacter, text);
      if (decision.IsCorrection)
      {
        if (!mayStart)
        {
          return KeyStep.Wait;
        }

        ReportDecision(WordMoment.InsideWord, skipReason: null, start);
        StartAutomatic(key, stroke, character, WordMoment.InsideWord, decision, start, active, word.Length, text);
        return KeyStep.Start;
      }
    }

    Report(_buffer.TypeKey(stroke, character, _layout.Language));
    return KeyStep.Pass;
  }

  /// <summary>A key that ends the word. Enter and Tab have no character.</summary>
  private KeyStep EndWord(KeyEvent key, KeyStroke stroke, char character, bool mayCorrect, bool mayStart)
  {
    var word = _buffer.CurrentWord;
    var phrase = word.Phrase;
    var isMixed = word.IsMixed && word.LastChange != WordChange.Automatic;
    if (mayCorrect && !word.IsEmpty && !isMixed && IsOpenForCorrection(word, key))
    {
      // What counts is the layout of the text and not the one that is on: the user may have changed it after the word.
      var typedLayout = _layout.Language is null ? null : word.Layout;
      Span<char> text = stackalloc char[word.Length];
      var start = _time.GetTimestamp();
      var decision = Decide(word.Keys, word, typedLayout, WordMoment.EndOfWord, character, text);

      // After the deletion of a boundary the word is evaluated again and can be corrected already.
      if (decision.IsCorrection && !text.SequenceEqual(word.Text))
      {
        if (!mayStart)
        {
          return KeyStep.Wait;
        }

        ReportDecision(WordMoment.EndOfWord, skipReason: null, start);
        StartAutomatic(
          key, stroke, character, WordMoment.EndOfWord, decision, start, typedLayout, word.Length, text);
        return KeyStep.Start;
      }

      ReportDecision(WordMoment.EndOfWord, decision.SkipReason ?? SkipReason.NotNeeded, start);
      phrase = decision.Phrase;
    }
    else if (word is { LastChange: WordChange.Undone or WordChange.Manual, Layout: { } language })
    {
      phrase = word.Phrase.After(language, word.Text);
    }

    if (!word.IsEmpty && _isUndoUncounted)
    {
      _isUndoUncounted = false;
      if (word.LastChange == WordChange.Undone)
      {
        CountUndo(word.Text.ToString());
      }
    }

    TypeBoundary(stroke, character, _layout.Language, phrase);
    return KeyStep.Pass;
  }

  /// <summary>Tells whether the program may change the word without a command of the user.</summary>
  private bool IsOpenForCorrection(BufferedWord word, KeyEvent key) =>
    _configuration is { Settings.IsAutoCorrectionOn: true, Corrector: not null }

    // Backspace has another meaning with Ctrl, Alt and Win. A repeated key was passed when it was pressed, so its
    // release has to be passed too, and it cannot be a trigger.
    && key is { HasCommandModifier: false, IsRepeat: false }
    && word is { IsTextKnown: true, Start: not WordStart.InsideText }

    // The user has chosen the text (FR-18).
    && word.LastChange is WordChange.None or WordChange.Automatic;

  private CorrectionDecision Decide(
    ReadOnlySpan<KeyStroke> keys,
    BufferedWord word,
    Language? layout,
    WordMoment moment,
    char after,
    Span<char> text) =>
    _configuration.Corrector!.Decide(
      keys,
      _configuration.Layouts!,
      _configuration.Rules!,
      new CorrectionSituation(
        layout,
        word.Phrase,
        moment,
        word.GetSurroundings(after),
        _behavior.Mode,
        _configuration.Settings.IsLetterCaseCorrectionOn,
        _isCapsLockOn,
        MayBePart: word.Start == WordStart.AfterDeletion,
        IsLayoutCorrected: word.LastChange == WordChange.Automatic && word.PreviousLayout != word.Layout,
        IsPhraseStart: !word.HasWordBefore && !_behavior.IsTerminal,
        IsBeforeSpace: after == ' '),
      text);

  private void StartAutomatic(
    KeyEvent key,
    KeyStroke stroke,
    char character,
    WordMoment moment,
    CorrectionDecision decision,
    long decisionStart,
    Language? typedLayout,
    int charactersToDelete,
    ReadOnlySpan<char> text)
  {
    var detection = new CorrectionStep(CorrectionOperation.Detection, decisionStart, _time.GetTimestamp());
    var newText = text.ToString();
    var isEnd = moment == WordMoment.EndOfWord;
    var isKey = character is KeyboardLayout.NoCharacter or ' ';
    var mark = new BoundaryMark(character, _layout.Language, stroke)
      .Follow(typedLayout, decision.Language, isUndo: false, _configuration.Layouts!);
    var request = new ReplacementRequest
    {
      Field = _focus.Field,
      CharactersToDelete = charactersToDelete,
      Text = newText,
      BoundaryKey = isEnd && isKey ? key : null,
      BoundaryMark = isEnd && !isKey ? mark.Text : KeyboardLayout.NoCharacter,

      // The layout was right if only the letter case is wrong, and the user may have changed it since.
      TargetLayout = decision.Reason == CorrectionReason.LetterCase ? _layout.Language : decision.Language,
      MustTurnCapsLockOff = decision.MustTurnCapsLockOff,
      HeldModifiers = key.Modifiers,
      Behavior = _behavior,
    };
    Start(request, new PendingCorrection
    {
      Kind = CorrectionKind.Automatic,
      Change = WordChange.Automatic,
      Word = newText,
      TypedLayout = typedLayout,
      TextLayout = decision.Language,
      Reason = decision.Reason,
      Moment = moment,
      Detection = detection,
      Stroke = stroke,
      Character = character,
      TriggerLayout = _layout.Language,
      Phrase = decision.Phrase,
    });
    _commands.Replace(request);
  }

  /// <summary>The hotkey for the last word (FR-30 to FR-32).</summary>
  private KeyStep ConvertWord(KeyEvent key, bool mayStart)
  {
    var word = _buffer.LastWord;

    // After a dead key nobody knows how many characters to delete.
    if (word.IsEmpty || !word.IsTextKnown)
    {
      return KeyStep.Swallow;
    }

    Span<char> text = stackalloc char[word.Length];
    var isReadable = ManualConversion.TryConvert(
      word, _configuration.Layouts!, _configuration.Corrector, text, out var layout);
    var isSame = text.SequenceEqual(word.Text) && (layout is null || layout == _layout.Language);
    if (!isReadable || isSame)
    {
      return KeyStep.Swallow;
    }

    if (!mayStart)
    {
      return KeyStep.Wait;
    }

    Span<char> after = stackalloc char[_buffer.TextAfterLastWord.Length];
    _buffer.ReadTextAfterReplacement(layout, _configuration.Layouts!, after);
    var isUndo = word.LastChange == WordChange.Automatic;
    var request = new ReplacementRequest
    {
      Field = _focus.Field,
      CharactersToDelete = word.Length + after.Length,
      Text = string.Concat(text, after),
      TargetLayout = layout,
      HeldModifiers = key.Modifiers,
      Behavior = _behavior,
    };
    Start(request, new PendingCorrection
    {
      Kind = isUndo ? CorrectionKind.Undo : CorrectionKind.Manual,
      Change = isUndo ? WordChange.Undone : WordChange.Manual,
      Word = text.ToString(),
      TypedLayout = word.Layout,
      TextLayout = layout,
      IsRepetition = word.LastChange is WordChange.Undone or WordChange.Manual,
    });
    _commands.Replace(request);
    return KeyStep.Start;
  }

  /// <summary>The hotkey for the selected text (FR-33).</summary>
  private KeyStep ConvertSelection(KeyEvent key, bool mayStart)
  {
    if (!mayStart)
    {
      return KeyStep.Wait;
    }

    var request = new SelectionRequest
    {
      Field = _focus.Field,
      Layouts = _configuration.Layouts!,
      ActiveLayout = _layout.Language,
      HeldModifiers = key.Modifiers,
      Behavior = _behavior,
    };
    Start(request, new PendingCorrection { Kind = CorrectionKind.Selection });
    _commands.ConvertSelection(request);
    return KeyStep.Start;
  }

  private void Start(InputRequest request, PendingCorrection? correction)
  {
    if (correction is not null)
    {
      correction.Mode = _behavior.Mode;
      correction.ProcessName = _focus.ProcessName;
    }

    _request = request;
    _correction = correction;
    _requestedAt = _time.GetTimestamp();
  }

  /// <summary>Ends a correction and continues with the held keys.</summary>
  /// <param name="correction">The correction.</param>
  /// <param name="outcome">How it ended.</param>
  /// <param name="isTextSent">Whether the text and the boundary key are typed.</param>
  /// <param name="isWorkerLate">Whether the held keys must not wait for the worker.</param>
  private void Finish(PendingCorrection correction, InputOutcome outcome, bool isTextSent, bool isWorkerLate)
  {
    var duration = _time.GetElapsedTime(_requestedAt);
    var replacement = _request as ReplacementRequest;
    var steps = _request!.Steps;
    if (correction.Detection is { } detection)
    {
      steps = [detection, .. steps];
    }

    // The queue stays closed until all keys are sent, also while the events are reported.
    _isReleasing = true;
    _request = null;
    _correction = null;
    if (isTextSent || correction.IsByHotkey)
    {
      _held.RemoveFirst(1);
    }

    var isTextKnown = !correction.IsDetached
      && (IsTextSent(outcome) || outcome is InputOutcome.NothingSelected or InputOutcome.ClipboardBusy);
    if (!isTextKnown)
    {
      Report(_buffer.Reset(BufferResetReason.ReplacementFailed, WordStart.InsideText));
    }
    else if (IsTextSent(outcome))
    {
      Apply(correction);
      if (replacement is { MustTurnCapsLockOff: true })
      {
        _isCapsLockOn = false;
      }

      var layout = replacement is null ? correction.TextLayout : replacement.TargetLayout;
      if (outcome == InputOutcome.Completed && layout is { } language)
      {
        _layout = ActiveLayout.Working(language);
        _layoutKnownAt = _time.GetTimestamp();
      }
    }

    _events.OnCorrection(new CorrectionReport(
      correction.Kind,
      outcome,
      correction.TypedLayout,
      correction.TextLayout,
      correction.Reason,
      correction.Moment,
      correction.Mode,
      duration)
    {
      Steps = steps,
      ProcessName = correction.ProcessName,
      IsRepetition = correction.IsRepetition,
    });
    UpdateObstacles();
    SendHeldKeys(isTextKnown, isWorkerLate);
  }

  /// <summary>Tells the buffer what is on the screen now.</summary>
  private void Apply(PendingCorrection correction)
  {
    if (correction.Kind == CorrectionKind.Selection)
    {
      Report(_buffer.Reset(BufferResetReason.OtherKey));
      return;
    }

    if (correction.Moment == WordMoment.InsideWord)
    {
      _buffer.TypeKey(correction.Stroke, correction.Character, correction.TypedLayout);
    }

    if (correction.Moment == WordMoment.EndOfWord)
    {
      TypeBoundary(correction.Stroke, correction.Character, correction.TriggerLayout, correction.Phrase);
    }

    // Enter and Tab end the phrase, and the buffer has forgotten the word.
    if (!correction.IsByPhraseEnd)
    {
      _buffer.ReplaceLastWord(correction.Word, correction.TextLayout, correction.Change, _configuration.Layouts!);
    }

    if (correction.Kind == CorrectionKind.Undo)
    {
      // Inside a word its text is not the word of a rule yet.
      _isUndoUncounted = !_buffer.CurrentWord.IsEmpty;
      if (!_isUndoUncounted)
      {
        CountUndo(correction.Word);
      }
    }
  }

  /// <summary>
  /// Decides on the held keys in their order and sends them. Afterwards the engine is idle, waits for the replay, or has
  /// started the next correction.
  /// </summary>
  private void SendHeldKeys(bool mayCorrect, bool isWorkerLate)
  {
    // With a late worker this repeats, because keys can arrive while the others are sent.
    _isReleasing = true;
    while (_held.Count > 0)
    {
      var keys = new List<KeyEvent>(_held.Count);
      var decided = 0;
      while (decided < _held.Count)
      {
        var step = Handle(_held[decided], mayCorrect, mayStart: decided == 0);
        if (step == KeyStep.Start)
        {
          _isReleasing = false;
          return;
        }

        if (step == KeyStep.Wait)
        {
          break;
        }

        if (step == KeyStep.Pass)
        {
          keys.Add(_held[decided]);
          decided++;
        }
        else if (decided == 0)
        {
          // Removed at once, so that a trigger is always the first one.
          _held.RemoveFirst(1);
        }
        else
        {
          decided++;
        }
      }

      if (keys.Count == 0)
      {
        _held.RemoveFirst(decided);
        continue;
      }

      if (!isWorkerLate)
      {
        var request = new ReplayRequest([.. keys]);
        Start(request, correction: null);
        _isReleasing = false;
        _held.RemoveFirst(decided);
        _commands.Replay(request);
        return;
      }

      _commands.Release(keys.ToArray());
      _held.RemoveFirst(decided);
    }

    _isReleasing = false;
  }

  /// <summary>The text before the cursor is another one now, so a running correction makes no sense any more.</summary>
  private void Interrupt()
  {
    if (_request is null || _correction is not { } correction)
    {
      return;
    }

    if (_request.TryCancel())
    {
      Finish(correction, InputOutcome.Interrupted, isTextSent: false, isWorkerLate: false);
    }
    else
    {
      // The text is being typed. The keys wait for the end, but the buffer must not learn the word.
      correction.IsDetached = true;
    }
  }

  private void TypeBoundary(KeyStroke stroke, char character, Language? layout, PhraseContext phrase)
  {
    if (character == KeyboardLayout.NoCharacter)
    {
      _buffer.EndPhrase();
    }
    else
    {
      Report(_buffer.TypeBoundary(character, phrase, stroke, layout));
    }
  }

  private void CountUndo(string word)
  {
    if (_undoCounter.Add(word))
    {
      _commands.OfferRule(new RuleOffer(word));
    }
  }

  private void Report(BufferResetReason? reason)
  {
    if (reason is { } known)
    {
      _events.OnBufferReset(known);
    }
  }

  private void ReportDecision(WordMoment moment, SkipReason? skipReason, long start) =>
    _events.OnDecision(new DecisionReport(moment, skipReason, _behavior.Mode, _time.GetElapsedTime(start)));

  private void UpdateObstacles()
  {
    var obstacles = FindObstacles();
    if (obstacles != Obstacles)
    {
      Obstacles = obstacles;
      _events.OnObstaclesChanged(obstacles);
    }
  }

  private AutoCorrectionObstacles FindObstacles()
  {
    var isManual = _behavior.Mode is ApplicationMode.ManualOnly or ApplicationMode.Off;
    return When(!_configuration.Settings.IsAutoCorrectionOn, AutoCorrectionObstacles.TurnedOff)
      | When(_layout.Language is null, AutoCorrectionObstacles.ForeignLayout)
      | When(isManual, AutoCorrectionObstacles.ApplicationMode)
      | When(_focus.State == FieldState.Elevated, AutoCorrectionObstacles.ElevatedWindow)
      | When(_focus.State == FieldState.Password, AutoCorrectionObstacles.PasswordField)
      | When(_configuration.Layouts is null, AutoCorrectionObstacles.MissingLayout)
      | When(_configuration.Corrector is null, AutoCorrectionObstacles.MissingData);

    static AutoCorrectionObstacles When(bool isTrue, AutoCorrectionObstacles obstacle) =>
      isTrue ? obstacle : AutoCorrectionObstacles.None;
  }
}
