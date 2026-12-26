using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Input;

/// <summary>
/// Everything that the input thread does with an event, without the thread itself. No method throws, because the callers
/// are callbacks of Windows, where an exception would end the program.
/// </summary>
/// <param name="engine">The engine. After the start only the input thread uses it.</param>
/// <param name="commands">Sends the keys that the engine gives back after a failure.</param>
/// <param name="events">Gets the failures.</param>
/// <param name="time">The clock of the engine.</param>
/// <param name="system">The keyboard.</param>
/// <param name="metrics">Gets the duration of the hook.</param>
/// <param name="installHook">Installs the hook instead of the old one and tells whether that worked.</param>
internal sealed class InputHandler(
  CorrectionEngine engine,
  ICorrectionCommands commands,
  IInputEvents events,
  TimeProvider time,
  IInputSystem system,
  InputMetrics metrics,
  Func<bool> installHook)
{
  // Laptops send it for keys such as the brightness. It has no effect on the engine.
  private const byte NoVirtualKey = 0xFF;

  private const byte Tab = 0x09;
  private const byte Enter = 0x0D;

  private readonly KeyTranslator _translator = new(system);
  private readonly HookWatchdog _watchdog = new(time);
  private bool _isStopped;

  /// <summary>When <see cref="CheckTime"/> has to be called, or null.</summary>
  internal TimeSpan? TimeToDeadline => engine.TimeToDeadline;

  /// <summary>Handles an event of the hook. It allocates nothing, unless a correction starts or something fails.</summary>
  /// <returns>Whether the hook has to swallow the event.</returns>
  internal bool HandleKey(in User32.KeyboardHookInfo info)
  {
    if (_isStopped)
    {
      return false;
    }

    if (OwnInput.Is(info))
    {
      // A held Tab or Enter reaches the program only now.
      AnnounceEffects(info);
      return false;
    }

    var start = time.GetTimestamp();
    var isHeld = Decide(info);
    try
    {
      metrics.RecordDuration(time.GetElapsedTime(start));
    }
    catch (Exception exception)
    {
      // A listener of the metrics failed. The key must not be handled twice because of that.
      Report(InputProblem.HandlerFailed, exception);
    }

    if (!isHeld)
    {
      AnnounceEffects(info);
    }

    return isHeld;
  }

  /// <summary>Handles a key event of Raw Input, which is only the second opinion about the hook.</summary>
  internal void HandleRawKey(in User32.RawKeyboardInfo key)
  {
    // Raw Input also reports the parts of some long scan codes, without a virtual key, and errors of the keyboard.
    if (_isStopped
      || key.ExtraInfo == OwnInput.Marker
      || key.VirtualKey is 0 or >= NoVirtualKey
      || key.ScanCode >= byte.MaxValue)
    {
      return;
    }

    var isDown = (key.Flags & User32.RawKeyUp) == 0;
    if (_watchdog.Confirm((byte)key.VirtualKey, (byte)key.ScanCode, isDown) || !system.IsDesktopActive())
    {
      return;
    }

    if (system.IsOwnWindowFocused())
    {
      // Normal: Windows does not call the hook then.
      _translator.Forget();
      return;
    }

    if (_watchdog.MissKey())
    {
      ReinstallHook();
    }
  }

  /// <summary>Handles a mouse event of Raw Input (FR-63).</summary>
  internal void HandleRawMouse(in User32.RawMouseInfo mouse)
  {
    if ((mouse.ButtonFlags & User32.RawAnyButtonDown) != 0)
    {
      // One window for a screenshot can lie on each screen, so the program counts and not the window.
      Run(engine => engine.ClickMouse(
        engine.SnippingWindow is { } window && system.IsMouseInProgramOf((nint)window)));
      AnnounceMove();
    }
  }

  /// <summary>Another desktop or session gets or got the keys, or the computer slept (SEC-5).</summary>
  internal void InterruptSession()
  {
    _watchdog.Forget();
    _translator.Forget();
    Run(static engine => engine.LockSession());
  }

  internal void CheckTime() => Run(static engine => engine.CheckTime());

  /// <summary>Lets the engine work outside the hook.</summary>
  internal void Run(Action<CorrectionEngine> work)
  {
    if (_isStopped)
    {
      return;
    }

    try
    {
      work(engine);
    }
    catch (Exception exception)
    {
      ReleaseHeldKeys();
      Report(InputProblem.HandlerFailed, exception);
    }
  }

  /// <summary>Starts to compare the hook with Raw Input.</summary>
  internal void StartWatchdog() => _watchdog.IsOn = true;

  /// <summary>
  /// Compiles the way of a key, so that the first real key does not wait for the compiler. The key changes nothing, and
  /// it is not measured, because no user waits for it.
  /// </summary>
  internal void WarmUp()
  {
    Decide(new() { VirtualKey = NoVirtualKey });
    Decide(new() { VirtualKey = NoVirtualKey, Flags = User32.KeyUpFlag });
  }

  /// <summary>Sends the held keys. Afterwards every key passes.</summary>
  internal void Stop()
  {
    if (!_isStopped)
    {
      _isStopped = true;
      ReleaseHeldKeys();
    }
  }

  internal void Report(InputProblem problem, Exception? exception = null)
  {
    try
    {
      events.OnProblem(problem, exception?.GetType());
    }
    catch (Exception)
    {
      // The report itself failed. There is no other place for it, and the keyboard is more important.
    }
  }

  /// <summary>Tells what a key can change that goes to the program or to Windows now.</summary>
  private void AnnounceEffects(in User32.KeyboardHookInfo info)
  {
    if (info.VirtualKey is Tab or Enter && (info.Flags & User32.KeyUpFlag) == 0)
    {
      AnnounceMove();
    }

    if (LayoutKeys.CanSwitch((byte)info.VirtualKey, system))
    {
      try
      {
        events.OnLayoutMayChange();
      }
      catch (Exception exception)
      {
        Report(InputProblem.HandlerFailed, exception);
      }
    }
  }

  private void AnnounceMove()
  {
    try
    {
      events.OnFocusMayMove();
    }
    catch (Exception exception)
    {
      Report(InputProblem.HandlerFailed, exception);
    }
  }

  private bool Decide(in User32.KeyboardHookInfo info)
  {
    var isHeld = false;
    try
    {
      isHeld = Process(info);
    }
    catch (Exception exception)
    {
      // The keys before this one are sent first, and then the hook passes it.
      ReleaseHeldKeys();
      Report(InputProblem.HandlerFailed, exception);
    }

    _watchdog.SeeKey(
      (byte)info.VirtualKey, (byte)info.ScanCode, isDown: (info.Flags & User32.KeyUpFlag) == 0, isPassed: !isHeld);
    return isHeld;
  }

  private bool Process(in User32.KeyboardHookInfo info)
  {
    if (info.VirtualKey == KeyTranslator.Packet)
    {
      if ((info.Flags & User32.KeyUpFlag) == 0)
      {
        engine.ReceiveForeignText();
      }

      return false;
    }

    return engine.ProcessKey(_translator.Translate(info, engine.IsHolding)) == KeyAction.Hold;
  }

  private void ReinstallHook()
  {
    var isInstalled = installHook();
    _translator.Forget();

    // Keys are missing, so the engine must forget the text. If it held keys, nobody else would send them.
    ReleaseHeldKeys();
    if (!isInstalled)
    {
      Report(InputProblem.HookNotInstalled);
    }
    else
    {
      try
      {
        metrics.CountReinstall();
        events.OnHookReinstalled();
      }
      catch (Exception exception)
      {
        Report(InputProblem.HandlerFailed, exception);
      }
    }

    if (_watchdog.IsHopeless)
    {
      Report(InputProblem.HookNotRecovering);
    }
  }

  private void ReleaseHeldKeys()
  {
    try
    {
      var keys = engine.Recover();
      if (keys.Count > 0)
      {
        commands.Release(keys.ToArray());
      }
    }
    catch (Exception exception)
    {
      Report(InputProblem.HandlerFailed, exception);
    }
  }
}
