using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Replacement;

namespace KeyboardSwitcher.Windows.Selection;

/// <summary>Converts the selected text over the clipboard, without the thread itself.</summary>
/// <remarks>
/// <code>
///   0 ms   save the clipboard ...................... busy or slow: nothing was changed
///          Ctrl+C, new content? .................... no: nothing is selected
/// 300 ms   read, convert, promise the new text ..... in one step, so that nothing comes between
///          TryBegin, Ctrl+V
///          the program reads the promised text ..... now it has the new text
///          switch the layout, restore, answer
/// 500 ms   the engine gives up and releases the keys
///          but the clipboard is still watched until a late program has copied or pasted, then restored
/// </code>
/// <para>
/// The new text is only promised (delayed rendering), so Windows tells when the program reads it. Without that signal
/// the clipboard would be restored too early in a slow program, which would then paste the old content. If this process
/// ends in the middle, the promise ends with it, and the text does not stay on the clipboard.
/// </para>
/// <para>
/// The clipboard is restored after every way out once a new content has appeared, except if somebody else has replaced
/// it since: what the user or a program copied later wins.
/// </para>
/// <para>
/// The converted text is not selected afterwards. The program would have to press Shift+Left for each character, and
/// programs count line ends, indents and combined characters in different ways.
/// </para>
/// </remarks>
internal sealed class SelectionConverter
{
  /// <summary>
  /// The time from the request until the clipboard has to be saved, until the selection has to be copied, and until the
  /// layout has to be on. A program can use the whole rest up to <see cref="CorrectionEngine.TimeLimit"/> for the paste.
  /// </summary>
  internal static readonly TimeSpan SaveTime = TimeSpan.FromMilliseconds(150);

  internal static readonly TimeSpan CopyTime = TimeSpan.FromMilliseconds(300);
  internal static readonly TimeSpan LayoutTime = TimeSpan.FromMilliseconds(450);

  /// <summary>
  /// How long a program may need for the paste if the first reader was another one, for example a clipboard manager. Then
  /// there is no signal.
  /// </summary>
  internal static readonly TimeSpan UnknownReaderTime = TimeSpan.FromMilliseconds(150);

  /// <summary>The time after the first reading, because some programs read more than once.</summary>
  internal static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(30);

  /// <summary>
  /// How long the clipboard is watched for a program that hangs. Afterwards the text of this program must not stay there.
  /// </summary>
  internal static readonly TimeSpan LateTime = TimeSpan.FromSeconds(2);

  /// <summary>How long another program may block the clipboard before the old content is given up.</summary>
  internal static readonly TimeSpan RestoreTime = TimeSpan.FromSeconds(1);

  private const byte C = 0x43;
  private const byte V = 0x56;
  private const byte LeftCtrl = 0xA2;
  private static readonly PhysicalKey CKey = new(0x2E);
  private static readonly PhysicalKey VKey = new(0x2F);
  private static readonly PhysicalKey LeftCtrlKey = new(0x1D);
  private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(1);
  private static readonly TimeSpan RetryInterval = TimeSpan.FromMilliseconds(5);
  private static readonly TimeSpan LookTime = TimeSpan.FromMilliseconds(20);
  private static readonly TimeSpan LooksTime = TimeSpan.FromMilliseconds(100);

  private readonly IReplacementSystem _system;
  private readonly IClipboardSystem _clipboard;
  private readonly Func<FocusSnapshot> _getFocus;
  private readonly Action<ReplacementProblem, Exception?> _report;
  private readonly TimeProvider _time;
  private readonly ClipboardFormats _formats;
  private readonly KeySequence _sequence = new();
  private readonly KeySender _sender;
  private readonly TypingTarget _target;
  private readonly LayoutSwitcher _switcher;
  private volatile bool _isStopping;

  /// <summary>Creates the converter.</summary>
  /// <param name="system">The input of Windows.</param>
  /// <param name="clipboard">The clipboard.</param>
  /// <param name="layouts">The installed layouts.</param>
  /// <param name="getFocus">Returns the current focus on any thread.</param>
  /// <param name="report">Gets the failures. It does not throw.</param>
  /// <param name="time">The clock of the engine.</param>
  internal SelectionConverter(
    IReplacementSystem system,
    IClipboardSystem clipboard,
    LayoutReader layouts,
    Func<FocusSnapshot> getFocus,
    Action<ReplacementProblem, Exception?> report,
    TimeProvider time)
  {
    _system = system;
    _clipboard = clipboard;
    _getFocus = getFocus;
    _report = report;
    _time = time;
    _formats = new(clipboard);
    _sender = new(system, layouts);
    _target = new(system, getFocus);
    _switcher = new(system, _sender, layouts, time);
  }

  private long Now => _time.GetTimestamp();

  /// <summary>Ends the waiting for late programs, so that the thread can end. It can be called on every thread.</summary>
  internal void Stop() => _isStopping = true;

  /// <summary>Converts the text. It does not throw.</summary>
  /// <param name="request">The request.</param>
  /// <param name="requestedAt">The timestamp of the request, because it may have waited for the thread.</param>
  /// <param name="complete">
  /// Gets the outcome and the layout of the new text. If the program was late, the clipboard is restored only after it.
  /// </param>
  internal void Convert(SelectionRequest request, long requestedAt, Action<InputOutcome, Language?> complete)
  {
    var work = new Work(request, requestedAt);
    try
    {
      var (outcome, layout) = TryRun(work);

      // Before the answer, because one of the held keys can be Ctrl+V.
      var isRestored = !work.IsWaiting
        && (!work.IsClipboardChanged
          || Measure(work, CorrectionOperation.ClipboardRestore, () => TryRestore(work, After(Now, LookTime))));
      complete(outcome, layout);
      if (!isRestored)
      {
        WaitForCopy(work);
        WaitForPaste(work);
        if (!TryRestore(work, After(Now, RestoreTime)))
        {
          _report(ReplacementProblem.ClipboardNotRestored, null);
        }
      }
    }
    catch (Exception exception)
    {
      _report(ReplacementProblem.WorkerFailed, exception);
    }
    finally
    {
      work.Old?.Clear();
    }
  }

  private (InputOutcome Outcome, Language? Layout) TryRun(Work work)
  {
    try
    {
      return (Run(work), work.Layout);
    }
    catch (Exception exception)
    {
      _report(ReplacementProblem.WorkerFailed, exception);
      return (work.IsPasted ? InputOutcome.LayoutNotChanged : InputOutcome.Failed, work.Layout);
    }
  }

  private InputOutcome Run(Work work)
  {
    // Before the clipboard is touched: it is none of our business in a password field (SEC-4).
    if (_target.FindObstacle(work.Request.Field, work.Request.HeldModifiers) is { } obstacle)
    {
      return obstacle;
    }

    return Measure(work, CorrectionOperation.Copy, () => Save(work) ?? Copy(work))
      ?? Measure(work, CorrectionOperation.Conversion, () => Exchange(work))
      ?? Measure(work, CorrectionOperation.Paste, () => Paste(work));
  }

  private T Measure<T>(Work work, CorrectionOperation operation, Func<T> run)
  {
    var start = Now;
    var result = run();
    work.Request.AddStep(new CorrectionStep(operation, start, Now));
    return result;
  }

  /// <summary>Keeps the content of the user.</summary>
  /// <returns>The outcome if the work ends here, or null. The same holds for the next steps.</returns>
  private InputOutcome? Save(Work work)
  {
    var deadline = After(work.RequestedAt, SaveTime);
    while (!_clipboard.TryOpen())
    {
      if (work.Request.IsAbandoned || Now >= deadline)
      {
        return InputOutcome.ClipboardBusy;
      }

      Wait(RetryInterval);
    }

    try
    {
      work.Old = ClipboardContent.Read(_clipboard, _formats, () => Now < deadline);
      work.KnownSequence = _clipboard.SequenceNumber;
      return work.Old is null ? InputOutcome.ClipboardBusy : null;
    }
    finally
    {
      _clipboard.Close();
    }
  }

  private InputOutcome? Copy(Work work)
  {
    if (SendShortcut(work, C, CKey, mayBegin: () => !work.Request.IsAbandoned) is { } failure)
    {
      return failure;
    }

    // Also if the engine gives up: the program copies in any case, and then the old content has to come back.
    var deadline = After(work.RequestedAt, CopyTime);
    while (!IsCopied(work))
    {
      if (Now < deadline)
      {
        Wait(PollInterval);
        continue;
      }

      var hasReadKeys = HasReadKeys(work);
      if (IsCopied(work))
      {
        return null;
      }

      // If the program had the time for the keys, there was nothing to copy (FR-35).
      work.IsCopyLate = !hasReadKeys;
      return hasReadKeys ? InputOutcome.NothingSelected : InputOutcome.Failed;
    }

    // Some programs write their content in several steps. The next look for messages comes after the last one.
    _system.WaitForMessageLoop(work.Window, FromTicks(Math.Max(0, deadline - Now)));
    IsCopied(work);
    return null;
  }

  private bool IsCopied(Work work)
  {
    _clipboard.HandleMessages();
    var sequence = _clipboard.SequenceNumber;
    if (sequence != work.KnownSequence)
    {
      work.KnownSequence = sequence;
      work.IsClipboardChanged = true;
    }

    return work.IsClipboardChanged;
  }

  /// <summary>Takes the selected text and puts the converted one there.</summary>
  private InputOutcome? Exchange(Work work)
  {
    var outcome = InputOutcome.ClipboardBusy;
    do
    {
      if (_clipboard.TryOpen())
      {
        try
        {
          var (isDone, result) = ExchangeOpen(work);
          if (isDone)
          {
            return result;
          }

          // Something without text, or the program is still writing.
          outcome = InputOutcome.NothingSelected;
        }
        finally
        {
          // The owner creates its data when it is read, and this counts as a change.
          work.KnownSequence = _clipboard.SequenceNumber;
          _clipboard.Close();
        }
      }

      Wait(RetryInterval);
    }
    while (!work.Request.IsAbandoned && Now < After(work.RequestedAt, CopyTime));

    return outcome;
  }

  private (bool IsDone, InputOutcome? Outcome) ExchangeOpen(Work work)
  {
    if (work.Request.IsAbandoned)
    {
      return (true, InputOutcome.Failed);
    }

    if (_target.FindObstacle(work.Request.Field, work.Request.HeldModifiers) is { } obstacle)
    {
      return (true, obstacle);
    }

    if (SelectedText.Read(_clipboard) is not { } text)
    {
      return (false, null);
    }

    if (SelectedText.IsUnselectedLine(_clipboard, _formats, text, _getFocus().ProcessName)
      || !SelectionConversion.TryConvert(
        text, work.Request.Layouts, work.Request.ActiveLayout, out var converted, out var layout))
    {
      return (true, InputOutcome.NothingSelected);
    }

    work.Layout = layout;

    // Without the marks the text would get into the clipboard history, so then it is not offered at all.
    var isOffered = _clipboard.Empty() && _formats.MarkAsPrivate(_clipboard) && _clipboard.Offer(converted);
    return (true, isOffered ? null : InputOutcome.Failed);
  }

  private InputOutcome Paste(Work work)
  {
    // A reader before the paste is a clipboard manager, or the program itself that looks at every new content.
    _clipboard.HandleMessages();
    work.IsReadEarly = _clipboard.GetReader(work.Window) != ClipboardReader.None;
    if (SendShortcut(work, V, VKey, work.Request.TryBegin) is { } failure)
    {
      return failure;
    }

    work.PastedAt = Now;
    work.IsPasteLate = true;
    while (!IsRead(work))
    {
      if (work.Request.IsAbandoned)
      {
        return InputOutcome.Failed;
      }

      if (!_clipboard.IsOwner)
      {
        // Somebody else has replaced the content, so the program pasted that or nothing.
        work.IsPasteLate = false;
        return InputOutcome.Failed;
      }

      Wait(PollInterval);
    }

    work.IsPasteLate = false;
    work.IsPasted = true;
    var settledAt = After(Now, SettleTime);
    LetReadKeys(work);
    var request = work.Request;
    var isLayoutOn = _switcher.Switch(
      request, work.Window, work.Layout!.Value, request.Behavior.LayoutSwitch, After(work.RequestedAt, LayoutTime));
    WaitUntil(settledAt);
    return isLayoutOn ? InputOutcome.Completed : InputOutcome.LayoutNotChanged;
  }

  private bool IsRead(Work work)
  {
    _clipboard.HandleMessages();
    return _clipboard.GetReader(work.Window) switch
    {
      ClipboardReader.None => false,
      ClipboardReader.Target when !work.IsReadEarly => true,
      _ => Now >= After(work.PastedAt, UnknownReaderTime),
    };
  }

  /// <summary>
  /// The program did not read its keys until the end, so it may still copy. Then the old content has to come back, but
  /// not if the user has copied something in another program meanwhile.
  /// </summary>
  private void WaitForCopy(Work work)
  {
    if (!work.IsCopyLate)
    {
      return;
    }

    var end = After(Now, LateTime);
    bool hasReadKeys;
    do
    {
      hasReadKeys = HasReadKeys(work);
      Wait(PollInterval);
      work.IsClipboardChanged = IsCopied(work) && _clipboard.IsOwnedBy(work.Window);
    }
    while (!hasReadKeys && !work.IsClipboardChanged && !_isStopping && Now < end);
  }

  /// <summary>The engine has given up, but Ctrl+V is on its way, and the program still has to find the new text.</summary>
  private void WaitForPaste(Work work)
  {
    if (!work.IsPasteLate)
    {
      return;
    }

    var end = After(work.PastedAt, LateTime);
    while (!_isStopping && _clipboard.IsOwner && Now < end)
    {
      if (IsRead(work))
      {
        LetReadKeys(work);
        WaitUntil(After(Now, SettleTime));
        return;
      }

      Wait(PollInterval);
    }
  }

  /// <summary>
  /// Tells whether the program had the time for the shortcut. One answer is no proof: a program that was busy until now
  /// answers before it reads the waiting keys. It would copy after the end of the work, and the content of the user
  /// would be lost.
  /// </summary>
  private bool HasReadKeys(Work work) => _system.WaitForMessageLoop(work.Window, LookTime) && LetReadKeys(work);

  /// <summary>Lets the program finish the shortcut, see <see cref="LayoutSwitcher.LooksPerEvent"/>.</summary>
  /// <returns>False if the program did not look for messages often enough in time.</returns>
  private bool LetReadKeys(Work work)
  {
    var end = After(Now, LooksTime);
    for (var looks = work.SentEvents * LayoutSwitcher.LooksPerEvent; looks > 0; looks--)
    {
      var rest = end - Now;
      if (rest <= 0 || !_system.WaitForMessageLoop(work.Window, FromTicks(rest)))
      {
        return false;
      }
    }

    return true;
  }

  /// <summary>Brings the old content back if the clipboard still has the content of this work.</summary>
  /// <returns>False if another program blocks the clipboard.</returns>
  private bool TryRestore(Work work, long end)
  {
    if (!work.IsClipboardChanged)
    {
      return true;
    }

    while (!_clipboard.TryOpen())
    {
      if (Now >= end)
      {
        return false;
      }

      Wait(RetryInterval);
    }

    try
    {
      // The promised text gets a new number when it is read, but the owner changes only with the content.
      if ((_clipboard.IsOwner || _clipboard.SequenceNumber == work.KnownSequence)
        && !work.Old!.Write(_clipboard, _formats))
      {
        _report(ReplacementProblem.ClipboardNotRestored, null);
      }

      return true;
    }
    finally
    {
      _clipboard.Close();
    }
  }

  /// <summary>
  /// Sends Ctrl with a key. The modifiers of the user are released before and pressed again after it, all in one step, so
  /// it makes no difference which hotkey is still down.
  /// </summary>
  /// <param name="work">The work.</param>
  /// <param name="virtualKey">The key.</param>
  /// <param name="key">Its place.</param>
  /// <param name="mayBegin">The last question before the input.</param>
  /// <returns>The outcome if nothing was sent, or null.</returns>
  private InputOutcome? SendShortcut(Work work, byte virtualKey, PhysicalKey key, Func<bool> mayBegin)
  {
    try
    {
      var modifiers = ModifierKeys.Read(_system);
      modifiers.Release(_sequence);
      _sequence.Add(LeftCtrl, LeftCtrlKey, isDown: true);
      _sequence.Press(virtualKey, key);
      _sequence.Add(LeftCtrl, LeftCtrlKey, isDown: false);
      modifiers.PressAgain(_sequence);
      work.SentEvents = _sequence.Events.Length;
      if (_target.FindObstacle(work.Request.Field, work.Request.HeldModifiers) is { } obstacle)
      {
        return obstacle;
      }

      return !mayBegin() ? InputOutcome.Failed : _sender.Send(_sequence) ? null : InputOutcome.InputBlocked;
    }
    finally
    {
      _sequence.Clear();
    }
  }

  private void WaitUntil(long end)
  {
    while (Now < end)
    {
      Wait(PollInterval);
    }
  }

  /// <summary>
  /// Waits and then answers other programs. This program can still be the owner of the clipboard from the last time, and
  /// a program that copies waits for the answer of the owner.
  /// </summary>
  private void Wait(TimeSpan span)
  {
    _system.Wait(span);
    _clipboard.HandleMessages();
  }

  private long After(long timestamp, TimeSpan span) =>
    timestamp + (long)(span.TotalSeconds * _time.TimestampFrequency);

  private TimeSpan FromTicks(long ticks) => TimeSpan.FromSeconds((double)ticks / _time.TimestampFrequency);

  /// <summary>What is known about one request.</summary>
  private sealed class Work(SelectionRequest request, long requestedAt)
  {
    public SelectionRequest Request { get; } = request;

    public long RequestedAt { get; } = requestedAt;

    public nint Window => (nint)Request.Field.Window;

    /// <summary>The content of the user. It is there before anything changes.</summary>
    public ClipboardContent? Old { get; set; }

    /// <summary>The number of the last content that belongs to this work.</summary>
    public uint KnownSequence { get; set; }

    /// <summary>Whether the old content has to come back.</summary>
    public bool IsClipboardChanged { get; set; }

    public Language? Layout { get; set; }

    /// <summary>The number of events of the last shortcut.</summary>
    public int SentEvents { get; set; }

    public long PastedAt { get; set; }

    public bool IsReadEarly { get; set; }

    public bool IsPasted { get; set; }

    /// <summary>Ctrl+C was sent, and nothing proves that the program has read it.</summary>
    public bool IsCopyLate { get; set; }

    /// <summary>Ctrl+V was sent, and the program has not read the new text.</summary>
    public bool IsPasteLate { get; set; }

    public bool IsWaiting => IsCopyLate || IsPasteLate;
  }
}
