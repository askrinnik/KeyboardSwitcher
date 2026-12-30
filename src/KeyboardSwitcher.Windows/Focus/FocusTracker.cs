using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Layouts;

namespace KeyboardSwitcher.Windows.Focus;

/// <summary>
/// Decides what is known about the focus, without the thread itself. It belongs to the focus thread and never waits.
/// </summary>
/// <remarks>
/// <code>
/// event, Tab, click, regular check
///   |
/// facts of Windows --> elevated, password style, console, cell of Excel: known at once
///   |
/// "unknown" is reported --> question to UI Automation --> answer --> text or password
///                                  |
///                                  +--> hangs: stays unknown, asked again
///                                  +--> reacts, but cannot tell: unknown for one second, then text
/// </code>
/// The last line is for programs without accessibility: they have to work too, and SEC-4 asks only for fields that can be
/// recognised. The question is repeated also then, so a late "password" still counts.
/// <para>
/// A page can move the focus of UI Automation through a list of suggestions while the user types into the field above it.
/// So an entry of a list is the same field, and an event in such a field asks without reporting "unknown" (FR-64).
/// </para>
/// </remarks>
internal sealed class FocusTracker(
  IFocusSystem system,
  IFieldQuestions questions,
  IFieldQuestions cursorQuestions,
  LayoutReader layouts,
  LayoutSettings settings,
  IFocusEvents events,
  TimeProvider time)
{
  /// <summary>
  /// How often the layout and the focused window are read. The icon has to follow within 300 ms (FR-73).
  /// </summary>
  internal static readonly TimeSpan CheckInterval = TimeSpan.FromMilliseconds(200);

  /// <summary>
  /// How often everything else is read: the keyboard list, and the field again, because a program can replace it or turn
  /// it into a password field without an event.
  /// </summary>
  internal static readonly TimeSpan SlowInterval = TimeSpan.FromMilliseconds(600);

  /// <summary>How long a program that reacts may stay without a useful answer before its field counts as text.</summary>
  internal static readonly TimeSpan AnswerPatience = TimeSpan.FromSeconds(1);

  /// <summary>How long a program gets to move its focus after a key or a click.</summary>
  internal static readonly TimeSpan MoveTime = TimeSpan.FromMilliseconds(30);

  /// <summary>How often the layout is read after a key that can switch it.</summary>
  internal static readonly TimeSpan LayoutInterval = TimeSpan.FromMilliseconds(15);

  /// <summary>How long a program gets to follow such a key.</summary>
  internal static readonly TimeSpan LayoutTime = TimeSpan.FromMilliseconds(500);

  /// <summary>
  /// How long a program gets to delete a character before it is asked what is left. It is longer than the pause between
  /// two characters of a held key, so the question comes only after the last one.
  /// </summary>
  internal static readonly TimeSpan DeletionTime = TimeSpan.FromMilliseconds(50);

  // Between two windows there is a moment without any. Print Screen must not lose the text because of it (FR-67).
  internal static readonly TimeSpan EmptyPatience = TimeSpan.FromMilliseconds(300);

  /// <summary>
  /// How long a program may take to give the focus back to its field after the snipping window. Windows first gives the
  /// foreground to the top window, and the program then moves the focus inside of it.
  /// </summary>
  internal static readonly TimeSpan ReturnPatience = TimeSpan.FromMilliseconds(300);

  // After a change the question is repeated at every check: the program may have answered before it moved the focus.
  private static readonly TimeSpan AttentionTime = TimeSpan.FromSeconds(1);

  // The limits of UI Automation end a question much earlier.
  private static readonly TimeSpan LostQuestionTime = TimeSpan.FromSeconds(5);

  // A layout that cannot be read would otherwise need the registry at every check.
  private static readonly TimeSpan NeededRefreshInterval = TimeSpan.FromSeconds(1);

  internal const string ConsoleClass = "ConsoleWindowClass";

  // The two windows of Excel that take the text of a cell (FR-68). The formula bar has another class.
  private const string ExcelProcess = "EXCEL";
  private const string ExcelGridClass = "EXCEL7";
  private const string ExcelEditorClass = "EXCEL6";

  // Browsers of the Chromium family and Electron. The first question makes them build the information about their fields,
  // and until then the answer is only the window.
  private const string ChromiumClass = "Chrome_WidgetWin_";

  // The overlay is a window of the Snipping Tool; older versions of Windows 11 have programs of their own for it.
  private static readonly string[] SnippingProcesses = ["SnippingTool", "ScreenClippingHost", "ScreenSketch"];

  private LayoutSettings _settings = settings;
  private FocusSnapshot _current = FocusSnapshot.Unknown;
  private FocusTarget _target;

  // The last field outside the snipping window. Its complete identity is needed at once after the return (FR-67).
  private FieldIdentity _returnField;
  private nint _returnTopWindow;
  private long? _returnUntil;

  // The facts of Windows are enough for this window, so there are no questions.
  private bool _isSettled;
  private bool _isAnswered;
  private bool _isWindowTheField;
  private bool _isAnswerLate;

  // The last answer named a part of the window, so its identity is a real one.
  private bool _isPartKnown;

  // The current field is a known text field, and a list of suggestions belongs to it.
  private bool _hasSuggestions;

  // The first event in such a field that no answer has followed yet, and the first one after the open question.
  private long? _movedAt;
  private long? _movedAfterQuestionAt;

  private long _question;
  private bool _isAsked;
  private long _askedAt;
  private long? _uselessSince;
  private long? _emptySince;
  private long? _askAt;
  private long _attentionUntil;
  private long? _nextLayoutCheck;
  private long _layoutAttentionUntil;

  // The question of the engine about the cursor, and the time to pass it on. The field must stay the same until then.
  private long _cursorQuestion;
  private long? _askCursorAt;
  private FieldIdentity _cursorField;

  private long _nextCheck = time.GetTimestamp();
  private long _nextSlowCheck = time.GetTimestamp();
  private long _nextNeededRefresh = time.GetTimestamp();

  /// <summary>The last reported focus.</summary>
  internal FocusSnapshot Current => Volatile.Read(ref _current);

  /// <summary>The time until <see cref="RunDue"/> has to be called.</summary>
  internal TimeSpan TimeToNextCheck
  {
    get
    {
      var next = Math.Min(
        Math.Min(_nextCheck, _askCursorAt ?? long.MaxValue),
        Math.Min(_askAt ?? long.MaxValue, _nextLayoutCheck ?? long.MaxValue));
      var rest = time.GetElapsedTime(time.GetTimestamp(), next);
      return rest > TimeSpan.Zero ? rest : TimeSpan.Zero;
    }
  }

  /// <summary>Does the regular work whose time has come.</summary>
  internal void RunDue()
  {
    var now = time.GetTimestamp();
    if (_askAt is { } askAt && now >= askAt)
    {
      _askAt = null;
      Look(isMoved: false);
    }

    if (now >= _askCursorAt)
    {
      _askCursorAt = null;
      if (IsCursorFieldCurrent())
      {
        cursorQuestions.Ask(_cursorQuestion, _target.Window);
      }
    }

    if (now < _nextCheck)
    {
      if (now >= _nextLayoutCheck)
      {
        _nextLayoutCheck = now < _layoutAttentionUntil ? After(now, LayoutInterval) : null;
        ReadLayoutOfWindow();
      }

      return;
    }

    // Before the work: an error must not repeat it without a pause.
    _nextCheck = After(now, CheckInterval);
    var isSlowCheck = now >= _nextSlowCheck;
    if (isSlowCheck)
    {
      _nextSlowCheck = After(now, SlowInterval);
    }

    var target = system.FindTarget();
    if (target.Window == 0 || target != _target || IsAnswerOverdue())
    {
      Look(isMoved: true);
    }
    else if (_askAt is null && (isSlowCheck || (!_isSettled && (!_isAnswered || now < _attentionUntil))))
    {
      Look(isMoved: false);
    }

    if (isSlowCheck)
    {
      RefreshLayouts();
    }

    ReadLayoutOfWindow();
  }

  /// <summary>Handles an event of Windows.</summary>
  internal void HandleEvent(nint window, bool isWindowItself)
  {
    if (system.FindTarget() == _target && _target.Window != 0)
    {
      // Windows repeats the event, for example when the user clicks into the field again.
      var isSameField = window == _target.Window && isWindowItself && (_isSettled || _isWindowTheField);

      // Lists and other windows in the background report their own focus, too.
      if (isSameField || !system.IsInside(window, _target.TopWindow))
      {
        return;
      }

      // Another window that takes the focus as a whole is no suggestion.
      if (_hasSuggestions && (window == _target.Window || !isWindowItself))
      {
        FollowSuggestions();
        return;
      }
    }

    Look(isMoved: true);
  }

  /// <summary>
  /// The program got a key or a click that often moves the focus. A program that draws its fields does not always report
  /// that, so until the answer the field counts as another one (SEC-4).
  /// </summary>
  internal void ExpectChange()
  {
    if (_target.Window == 0 || _isSettled || _isWindowTheField)
    {
      // Another window will be reported.
      return;
    }

    BeginQuestions();
    Publish(_current with { State = FieldState.Unknown });
    _askAt = After(time.GetTimestamp(), MoveTime);
  }

  /// <summary>
  /// Windows got a key that can switch the layout. The program of the window follows a little later, and nothing reports
  /// that.
  /// </summary>
  internal void ExpectLayoutChange()
  {
    var now = time.GetTimestamp();
    _layoutAttentionUntil = After(now, LayoutTime);
    _nextLayoutCheck = After(now, LayoutInterval);
    ReadLayoutOfWindow();
  }

  /// <summary>The engine wants to know what stands before the cursor. A newer question replaces an older one.</summary>
  internal void AskAboutCursor(long question)
  {
    _cursorQuestion = question;
    _cursorField = _current.Field;
    _askCursorAt = After(time.GetTimestamp(), DeletionTime);
  }

  /// <summary>
  /// Handles the answer about the cursor. It counts only for the field in which the engine asked; an entry of a list of
  /// suggestions, for example, has no cursor.
  /// </summary>
  internal void ReceiveCursor(long question, FieldAnswer answer)
  {
    if (question == _cursorQuestion
      && answer is { Kind: FieldAnswerKind.Field, IsPassword: false, Cursor: not CursorPlace.Unknown }
      && answer.Element == _cursorField.Element
      && IsCursorFieldCurrent())
    {
      events.OnCursorFound(question, answer.Cursor);
    }
  }

  /// <summary>Handles the answer to a question.</summary>
  internal void Receive(long question, FieldAnswer answer)
  {
    if (!_isAsked || question != _question)
    {
      return;
    }

    _isAsked = false;
    if (system.FindTarget() != _target)
    {
      // The answer may belong to either window.
      Look(isMoved: true);
      return;
    }

    if (answer.Kind == FieldAnswerKind.Field && _movedAt is not null && !IsUsefulAfterMove(answer))
    {
      Look(isMoved: true);
    }
    else if (IsSuggestionOfCurrentField(answer))
    {
      _hasSuggestions = true;
      ConfirmMove();
    }
    else if (answer.Kind == FieldAnswerKind.Hanging)
    {
      _uselessSince = null;
    }
    else if (answer.Kind == FieldAnswerKind.Field && (_isAnswered || answer.Element != 0 || !_isAnswerLate))
    {
      _isAnswered = true;
      _isWindowTheField = answer.Element == 0;
      _isPartKnown = !_isWindowTheField;
      var field = new FieldIdentity(_target.Window, answer.Element);

      // ExpectChange skips a field that is the window itself, so there Tab or a click could stay unnoticed.
      _hasSuggestions = _isPartKnown
        && !answer.IsPassword
        && (answer.Role != FieldRole.Other || (_hasSuggestions && field == _current.Field));
      ConfirmMove();
      if (!_current.IsSnippingWindow)
      {
        _returnField = field;
      }

      Publish(_current with
      {
        Field = field,
        State = answer.IsPassword ? FieldState.Password : FieldState.Text,
      });
    }
    else if (!_isAnswered)
    {
      if (answer.IsPassword)
      {
        Publish(_current with { State = FieldState.Password });
      }

      _uselessSince ??= time.GetTimestamp();
      if (time.GetElapsedTime(_uselessSince.Value) >= AnswerPatience)
      {
        _isAnswered = true;
        Publish(_current with { State = answer.IsPassword ? FieldState.Password : FieldState.Text });
      }
    }

    if (_movedAfterQuestionAt is not null && !_isAsked)
    {
      Ask();
    }
  }

  /// <summary>The user chose other layouts.</summary>
  internal void ChangeSettings(LayoutSettings settings)
  {
    _settings = settings;
    RefreshLayouts();
    ReadLayout();
  }

  /// <summary>Forgets everything after an error, so that the next check starts again.</summary>
  internal void Forget()
  {
    DropQuestion();
    _target = default;
    _emptySince = null;
    Publish(FocusSnapshot.Unknown);
  }

  private bool IsCursorFieldCurrent() =>
    _current.State == FieldState.Text && _current.Field == _cursorField && system.FindTarget() == _target;

  private long After(long timestamp, TimeSpan span) =>
    timestamp + (long)(span.TotalSeconds * time.TimestampFrequency);

  /// <summary>
  /// The page moved the focus in a field with suggestions. The field stays known, because the next letter often comes
  /// before the answer. An open question is not replaced: fast events would otherwise never let an answer through.
  /// </summary>
  private void FollowSuggestions()
  {
    var now = time.GetTimestamp();
    _attentionUntil = After(now, AttentionTime);
    _movedAt ??= now;
    if (_isAsked)
    {
      _movedAfterQuestionAt ??= now;
    }

    Look(isMoved: false);
  }

  /// <summary>
  /// The entry of a list belongs to the known text field. After Tab, Enter, a click or in another window nothing is known
  /// yet, so there the entry is a field of its own.
  /// </summary>
  private bool IsSuggestionOfCurrentField(FieldAnswer answer) =>
    answer is { Kind: FieldAnswerKind.Field, Role: FieldRole.Suggestion, IsPassword: false }
    && _isPartKnown
    && _current.State == FieldState.Text;

  /// <summary>
  /// Whether an answer after an event in a field with suggestions counts. Another text field does not if the focus moved
  /// again after the question, and Chromium names only the window as long as it does not know its field.
  /// </summary>
  private bool IsUsefulAfterMove(FieldAnswer answer) =>
    answer.IsPassword
    || IsSuggestionOfCurrentField(answer)
    || answer.Element == _current.Field.Element
    || (_movedAfterQuestionAt is null && (answer.Element != 0 || !_isAnswerLate));

  /// <summary>The answer covers every event before its question.</summary>
  private void ConfirmMove() => _movedAt = _hasSuggestions ? _movedAfterQuestionAt : null;

  /// <summary>Without an answer the field does not stay known for ever (SEC-4).</summary>
  private bool IsAnswerOverdue() =>
    _movedAt is { } movedAt && time.GetElapsedTime(movedAt) >= AnswerPatience;

  /// <summary>Reads the focused window and reports what is known about it.</summary>
  /// <param name="isMoved">
  /// Whether the focus may be in another field of the same window. Otherwise the last answer stays valid meanwhile.
  /// </param>
  private void Look(bool isMoved)
  {
    var target = system.FindTarget();
    var facts = target.Window == 0 ? null : system.Describe(target);
    if (facts is null)
    {
      LoseFocus();
      return;
    }

    var isOtherWindow = target != _target;
    _target = target;
    _emptySince = null;

    var isConsole = facts.TopClass == ConsoleClass;
    var isSnipping = SnippingProcesses.Contains(facts.ProcessName, StringComparer.OrdinalIgnoreCase);
    var cell = FindCell(target, facts);
    var knownState = FindKnownState(facts, isConsole, isCell: cell is not null);
    var isReturning = knownState is null && !isSnipping && IsReturning(target);
    if (!isSnipping && !isReturning)
    {
      // The last known field of this window, until the program answers.
      _returnField = _returnField.Window == target.Window ? _returnField : new(target.Window);
      _returnTopWindow = target.TopWindow;
    }

    var seen = new FocusSnapshot(
      isSnipping ? new(target.Window) : _returnField,
      FieldState.Unknown,
      isConsole ? BuiltInProfiles.ConsoleHost : facts.ProcessName,
      _current.Layout,
      isSnipping,
      cell);

    if (isReturning)
    {
      // Still the old field, but unknown: the keys of this moment are not stored, and they reset the buffer.
      DropQuestion();
      _isSettled = true;
      _askAt = _returnUntil;
      Publish(seen);
    }
    else if (knownState is { } state)
    {
      DropQuestion();
      _isSettled = true;
      Publish(seen with { Field = new(target.Window), State = state });
    }
    else if (isOtherWindow || isMoved || _isSettled)
    {
      _isAnswerLate = facts.FocusedClass.StartsWith(ChromiumClass, StringComparison.Ordinal);
      BeginQuestions();
      Publish(seen);
      Ask();
    }
    else
    {
      Publish(seen with { Field = _current.Field, State = _current.State });
      if (!_isAsked || time.GetElapsedTime(_askedAt) >= LostQuestionTime)
      {
        Ask();
      }
    }

    if (isOtherWindow)
    {
      // Only now, because a new layout needs the registry.
      RefreshLayouts();
      ReadLayout();
    }
  }

  /// <summary>
  /// Tells whether the top window of the old field has the focus after the snipping window, and the field can still get
  /// it (FR-67). Another field inside of the window is at once another one.
  /// </summary>
  private bool IsReturning(FocusTarget target)
  {
    if (target.Window != target.TopWindow
      || target.TopWindow != _returnTopWindow
      || target.Window == _returnField.Window)
    {
      _returnUntil = null;
      return false;
    }

    var now = time.GetTimestamp();
    if (_current.IsSnippingWindow)
    {
      _returnUntil = After(now, ReturnPatience);
    }

    return now < _returnUntil;
  }

  private static FieldState? FindKnownState(WindowFacts facts, bool isConsole, bool isCell) =>
    // Our own windows get no keys from the hook, and a question to them could wait for ourselves.
    facts.IsOwn ? FieldState.Unknown
    : facts.IsElevated ? FieldState.Elevated
    : facts.HasPasswordStyle ? FieldState.Password

    // A console does not tell that a program inside asks for a password.
    : isConsole ? FieldState.Text

    // Neither window of a cell can be a password field. The focus moves to the editor after the first letter and back
    // after Enter, and an answer would come only after the next letters, which would be lost (FR-68).
    : isCell ? FieldState.Text
    : null;

  private static CellPlace? FindCell(FocusTarget target, WindowFacts facts) =>
    ExcelProcess.Equals(facts.ProcessName, StringComparison.OrdinalIgnoreCase)
    && facts.FocusedClass is ExcelGridClass or ExcelEditorClass
      ? new(target.TopWindow, IsEditor: facts.FocusedClass == ExcelEditorClass)
      : null;

  private void LoseFocus()
  {
    DropQuestion();
    _target = default;
    _emptySince ??= time.GetTimestamp();
    Publish(
      time.GetElapsedTime(_emptySince.Value) < EmptyPatience
        ? _current with { State = FieldState.Unknown }
        : FocusSnapshot.Unknown);
  }

  private void BeginQuestions()
  {
    DropQuestion();
    _isSettled = false;
    _attentionUntil = After(time.GetTimestamp(), AttentionTime);
  }

  private void DropQuestion()
  {
    _isAsked = false;
    _isAnswered = false;
    _isWindowTheField = false;
    _isPartKnown = false;
    _hasSuggestions = false;
    _movedAt = null;
    _movedAfterQuestionAt = null;
    _uselessSince = null;
    _askAt = null;
  }

  private void Ask()
  {
    _isAsked = true;
    _askedAt = time.GetTimestamp();
    _movedAfterQuestionAt = null;
    questions.Ask(++_question, _target.Window);
  }

  /// <summary>Reports a focus. The same one is not reported again, whatever caused the check.</summary>
  private void Publish(FocusSnapshot focus)
  {
    if (focus with { Layout = _current.Layout } == _current)
    {
      return;
    }

    // Without a window nothing is known about the layout. In the moment between two windows the old one stays.
    var reading = _target.Window != 0
      ? layouts.ReadActive(_target.Window)
      : new LayoutReading(focus.Layout, null, time.GetTimestamp(), IsRefreshNeeded: false);
    Volatile.Write(ref _current, focus with { Layout = reading.Active });
    events.OnFocusChanged(_current, reading);
  }

  private void ReadLayoutOfWindow()
  {
    if (_emptySince is null)
    {
      ReadLayout();
    }
  }

  private void ReadLayout()
  {
    var reading = layouts.ReadActive(_target.Window);
    var now = time.GetTimestamp();
    if (reading.IsRefreshNeeded && now >= _nextNeededRefresh)
    {
      _nextNeededRefresh = After(now, NeededRefreshInterval);
      RefreshLayouts();
      reading = layouts.ReadActive(_target.Window);
    }

    if (reading.Active != _current.Layout)
    {
      Volatile.Write(ref _current, _current with { Layout = reading.Active });
    }

    events.OnLayoutRead(reading);
  }

  private void RefreshLayouts()
  {
    if (layouts.Refresh(_settings))
    {
      events.OnLayoutsChanged(layouts.Current);
    }
  }
}
