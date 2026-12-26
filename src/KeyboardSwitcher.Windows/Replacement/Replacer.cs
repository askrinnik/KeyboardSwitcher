using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Layouts;

namespace KeyboardSwitcher.Windows.Replacement;

/// <summary>
/// Carries out the requests of the engine, without the thread itself. No method throws: the engine waits for an outcome.
/// </summary>
/// <remarks>
/// <code>
/// Unicode     check --> TryBegin --> text --> layout
/// key codes   check --> layout --> check --> TryBegin --> text
/// </code>
/// Key codes get their characters from the active layout, so there the layout comes first.
/// </remarks>
/// <param name="system">Windows.</param>
/// <param name="layouts">The installed layouts.</param>
/// <param name="getFocus">Returns the current focus on any thread.</param>
/// <param name="report">Gets the failures. It does not throw.</param>
/// <param name="time">The clock of the engine.</param>
internal sealed class Replacer(
  IReplacementSystem system,
  LayoutReader layouts,
  Func<FocusSnapshot> getFocus,
  Action<ReplacementProblem, Exception?> report,
  TimeProvider time)
{
  /// <summary>
  /// The time for a whole request. The rest up to <see cref="CorrectionEngine.TimeLimit"/> is for the way back to the
  /// engine, so that it learns the real outcome.
  /// </summary>
  internal static readonly TimeSpan WorkTime = TimeSpan.FromMilliseconds(400);

  private const byte Backspace = 0x08;
  private const byte CapsLock = 0x14;
  private static readonly PhysicalKey BackspaceKey = new(0x0E);
  private static readonly PhysicalKey CapsLockKey = new(0x3A);
  private static readonly TimeSpan CapsLockPatience = TimeSpan.FromMilliseconds(20);
  private static readonly TimeSpan RetryInterval = TimeSpan.FromMilliseconds(5);
  private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(1);

  private readonly KeySequence _sequence = new();
  private readonly KeySender _sender = new(system, layouts);
  private readonly TypingTarget _target = new(system, getFocus);
  private readonly LayoutSwitcher _switcher = new(system, new KeySender(system, layouts), layouts, time);

  /// <summary>Replaces the text and changes the layout.</summary>
  /// <param name="request">The request.</param>
  /// <param name="requestedAt">The timestamp of the request, because it may have waited for the thread.</param>
  internal InputOutcome Replace(ReplacementRequest request, long requestedAt)
  {
    var isTextSent = false;
    try
    {
      var deadline = After(requestedAt, WorkTime);
      if (FindObstacle(request) is { } obstacle)
      {
        return obstacle;
      }

      var isByKeys = request.Behavior.TextInput == TextInputMethod.KeyCodes;
      if (isByKeys && !SwitchLayout(request, deadline))
      {
        // The keys would type other characters, and this program ignores Unicode input. So the old text stays (AL-4).
        return InputOutcome.Failed;
      }

      var start = time.GetTimestamp();
      var sendFailure = SendText(request, isByKeys, deadline);
      AddStep(request, CorrectionOperation.Replacement, start);
      if (sendFailure is { } failure)
      {
        return failure;
      }

      isTextSent = true;
      if (isByKeys)
      {
        _switcher.ExpectReading(_sequence.Events.Length);
      }

      var isLayoutOn = isByKeys || SwitchLayout(request, deadline);
      if (request.MustTurnCapsLockOff)
      {
        CheckCapsLock();
      }

      return isLayoutOn ? InputOutcome.Completed : InputOutcome.LayoutNotChanged;
    }
    catch (Exception exception)
    {
      report(ReplacementProblem.WorkerFailed, exception);
      return isTextSent ? InputOutcome.LayoutNotChanged : InputOutcome.Failed;
    }
    finally
    {
      _sequence.Clear();
    }
  }

  /// <summary>
  /// Sends held keys. Nobody else has them, so if a program blocks the input for a moment, the attempts go on until the
  /// engine gives up.
  /// </summary>
  internal InputOutcome Replay(ReplayRequest request)
  {
    try
    {
      var deadline = After(time.GetTimestamp(), WorkTime);
      _sender.AddUserKeys(_sequence, request.Keys.Span);
      if (!request.TryBegin())
      {
        // The engine sends the keys itself.
        return InputOutcome.Failed;
      }

      _switcher.ExpectReading(_sequence.Events.Length);
      if (_sender.Send(_sequence, WaitForRetry))
      {
        return InputOutcome.Completed;
      }

      report(ReplacementProblem.KeysLost, null);
      return InputOutcome.InputBlocked;

      bool WaitForRetry()
      {
        system.Wait(RetryInterval);
        return !request.IsAbandoned && time.GetTimestamp() < deadline;
      }
    }
    catch (Exception exception)
    {
      report(ReplacementProblem.WorkerFailed, exception);
      return InputOutcome.Failed;
    }
    finally
    {
      _sequence.Clear();
    }
  }

  private static nint WindowOf(ReplacementRequest request) => (nint)request.Field.Window;

  private long After(long timestamp, TimeSpan span) =>
    timestamp + (long)(span.TotalSeconds * time.TimestampFrequency);

  private InputOutcome? FindObstacle(ReplacementRequest request) =>
    _target.FindObstacle(request.Field, request.HeldModifiers);

  private bool SwitchLayout(ReplacementRequest request, long deadline)
  {
    if (request.TargetLayout is not { } target)
    {
      return true;
    }

    var start = time.GetTimestamp();
    var isLayoutOn = _switcher.Switch(request, WindowOf(request), target, request.Behavior.LayoutSwitch, deadline);
    AddStep(request, CorrectionOperation.LayoutSwitch, start);
    return isLayoutOn;
  }

  private void AddStep(ReplacementRequest request, CorrectionOperation operation, long start) =>
    request.AddStep(new CorrectionStep(operation, start, time.GetTimestamp()));

  /// <summary>Sends everything up to the boundary, in one step unless the application needs a pause.</summary>
  /// <returns>The failure, or null.</returns>
  private InputOutcome? SendText(ReplacementRequest request, bool isByKeys, long deadline)
  {
    var pause = TimeSpan.FromMilliseconds(request.Behavior.TextDelayMilliseconds);
    var isCapsLockOn = system.IsCapsLockOn();
    var keys = isByKeys ? FindActiveKeys(request) : null;
    var modifiers = ModifierKeys.Read(system);
    modifiers.Release(_sequence);
    if (request.MustTurnCapsLockOff && isCapsLockOn)
    {
      // Before the text, because it changes the characters of key codes.
      _sequence.Press(CapsLock, CapsLockKey);
      isCapsLockOn = false;
    }

    for (var i = 0; i < request.CharactersToDelete; i++)
    {
      _sequence.Press(Backspace, BackspaceKey);
    }

    if (pause > TimeSpan.Zero)
    {
      modifiers.PressAgain(_sequence);
    }
    else
    {
      AddText(request, keys, isCapsLockOn, modifiers);
    }

    if (FindObstacle(request) is { } obstacle)
    {
      return obstacle;
    }

    // If there is no time for the pause, the engine would send the held keys before the text.
    if (time.GetTimestamp() >= deadline - After(0, pause) || !request.TryBegin())
    {
      return InputOutcome.Failed;
    }

    if (!_sender.Send(_sequence))
    {
      return InputOutcome.InputBlocked;
    }

    if (pause == TimeSpan.Zero)
    {
      return null;
    }

    // Now the old text is deleted, so the new one follows even if the engine has given up: only a changed focus stops it.
    _sequence.Clear();
    system.Wait(pause);
    modifiers = ModifierKeys.Read(system);
    modifiers.Release(_sequence);
    AddText(request, keys, isCapsLockOn, modifiers);
    return FindObstacle(request) ?? (_sender.Send(_sequence) ? null : InputOutcome.InputBlocked);
  }

  private void AddText(ReplacementRequest request, ActiveKeys? keys, bool isCapsLockOn, ModifierKeys modifiers)
  {
    foreach (var character in request.Text)
    {
      AddCharacter(character, keys, isCapsLockOn);
    }

    if (request.BoundaryMark != KeyboardLayout.NoCharacter)
    {
      AddCharacter(request.BoundaryMark, keys, isCapsLockOn);
    }

    modifiers.PressAgain(_sequence);
    if (request.BoundaryKey is { } boundary)
    {
      _sequence.Press(boundary.VirtualKey, boundary.Key);
    }
  }

  private void AddCharacter(char character, ActiveKeys? keys, bool isCapsLockOn)
  {
    if (keys is not { } active
      || !TryGetStroke(active.Keys, character, isCapsLockOn, out var stroke)
      || system.GetVirtualKey(stroke.Key, active.Handle) is var virtualKey
        && KeyClassifier.Classify(virtualKey) != KeyClass.Text)
    {
      // The layout has no key for it.
      _sequence.Type(character);
      return;
    }

    var isShifted = (stroke.Modifiers & KeyModifiers.Shift) != 0;
    if (isShifted)
    {
      _sequence.Add(ModifierKeys.LeftShift, ModifierKeys.LeftShiftKey, isDown: true);
    }

    _sequence.Press(virtualKey, stroke.Key);
    if (isShifted)
    {
      _sequence.Add(ModifierKeys.LeftShift, ModifierKeys.LeftShiftKey, isDown: false);
    }
  }

  /// <summary>Finds a key that needs at most Shift.</summary>
  private static bool TryGetStroke(KeyboardLayout keys, char character, bool isCapsLockOn, out KeyStroke stroke)
  {
    if (!keys.TryGetStroke(character, out stroke) || (stroke.Modifiers & KeyModifiers.AltGr) != 0)
    {
      return false;
    }

    if (!isCapsLockOn || Types(stroke))
    {
      return true;
    }

    stroke = stroke with { Modifiers = stroke.Modifiers ^ KeyModifiers.Shift };
    return Types(stroke);

    bool Types(KeyStroke tried) =>
      keys.GetCharacter(tried with { Modifiers = tried.Modifiers | KeyModifiers.CapsLock }) == character;
  }

  /// <summary>Returns the keys of the layout that is on, also of a foreign one, or null if they are not known.</summary>
  private ActiveKeys? FindActiveKeys(ReplacementRequest request) =>
    layouts.Current.TryGet(system.GetActiveLayout(WindowOf(request)), out _, out var installed)
    && installed is { Keys: { } keys }
      ? new(keys, installed.Handle)
      : null;

  private void CheckCapsLock()
  {
    var end = After(time.GetTimestamp(), CapsLockPatience);
    while (system.IsCapsLockOn())
    {
      if (time.GetTimestamp() >= end)
      {
        // No second attempt: it could turn it on again if the first one is only late.
        report(ReplacementProblem.CapsLockStaysOn, null);
        return;
      }

      system.Wait(PollInterval);
    }
  }

  private readonly record struct ActiveKeys(KeyboardLayout Keys, nint Handle);
}
