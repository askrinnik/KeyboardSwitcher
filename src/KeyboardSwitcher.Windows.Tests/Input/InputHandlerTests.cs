using System.Diagnostics.Metrics;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Tests;
using KeyboardSwitcher.Core.Tests.Correction;
using KeyboardSwitcher.Core.Tests.Layouts;
using KeyboardSwitcher.Windows.Input;
using static KeyboardSwitcher.Windows.Tests.Input.HookEvents;

namespace KeyboardSwitcher.Windows.Tests.Input;

public sealed class InputHandlerTests : IDisposable
{
  private const byte Escape = 0x1B;
  private const byte B = 0x42;
  private const byte BScan = 0x30;

  private readonly FakeTime _time = new();
  private readonly FakeInputSystem _system = new();
  private readonly InputMetrics _metrics = new();
  private readonly Recorder _recorder;
  private readonly InputHandler _handler;

  public InputHandlerTests()
  {
    _recorder = new(_time);
    _handler = new(
      _recorder.Engine, _recorder, _recorder, _time, _system, _metrics, () => _system.InstallHook((_, _, _) => 0));
    _handler.StartWatchdog();
    _recorder.Resets.Clear();
  }

  public void Dispose() => _metrics.Dispose();

  [Fact]
  [Trait("Requirement", "FR-30")]
  public void HandleKey_WordAndHotkey_PassesTheWordAndSwallowsTheHotkey()
  {
    Assert.False(Press(A, AScan));
    Assert.True(Press(Pause, PauseScan));

    var request = Assert.IsType<ReplacementRequest>(Assert.Single(_recorder.Requests));
    Assert.Equal("ф", request.Text);
  }

  [Theory]
  [InlineData(LeftShift)]
  [InlineData(RightShift)]
  [Trait("Requirement", "FR-33")]
  public void HandleKey_ShiftPause_ConvertsTheSelection(byte shift)
  {
    _system.Down.Add(shift);

    Assert.True(_handler.HandleKey(Hook(Pause, PauseScan)));

    Assert.IsType<SelectionRequest>(Assert.Single(_recorder.Requests));
  }

  [Fact]
  [Trait("Requirement", "FR-33")]
  [Trait("Requirement", "FR-36")]
  public void HandleKey_CtrlPause_ConvertsTheSelectionOnlyIfItIsChosen()
  {
    _system.Down.Add(LeftCtrl);
    Assert.False(_handler.HandleKey(Hook(0x03, 0x46, isExtended: true)));
    Assert.False(_handler.HandleKey(Hook(0x03, 0x46, isDown: false, isExtended: true)));

    Assert.True(Hotkey.TryParse("Ctrl+Pause", out var chosen, out _));
    Assert.True(HotkeySettings.TryCreate(HotkeySettings.Default.ConvertWord, chosen, out var hotkeys, out _));
    _handler.Run(engine => engine.Configure(
      new(AppSettings.Default with { Hotkeys = hotkeys }, StandardLayouts.Both, corrector: null)));

    Assert.True(_handler.HandleKey(Hook(0x03, 0x46, isExtended: true)));

    Assert.IsType<SelectionRequest>(Assert.Single(_recorder.Requests));
  }

  [Fact]
  [Trait("Requirement", "FR-65")]
  public void HandleKey_OwnInput_PassesUnseen()
  {
    Press(A, AScan);
    Assert.False(_handler.HandleKey(Own(Escape)));
    Assert.False(_handler.HandleKey(Own(Pause, PauseScan)));
    Assert.Empty(_recorder.Resets);
    Assert.Empty(_recorder.Requests);

    // Also while the engine holds the keys of the user, because this is the replacement itself.
    Press(Pause, PauseScan);
    Assert.False(_handler.HandleKey(Own(B, BScan)));
    Assert.True(_handler.HandleKey(Hook(B, BScan)));
  }

  [Theory]
  [InlineData(0x09, 1)]
  [InlineData(0x0D, 1)]
  [InlineData(A, 0)]
  [Trait("Requirement", "SEC-4")]
  public void HandleKey_KeyReachesTheProgram_TellsThatTheFocusMayMove(byte key, int expected)
  {
    _handler.HandleKey(Hook(key));
    _handler.HandleKey(Hook(key, isDown: false));
    Assert.Equal(expected, _recorder.Moves);

    // The held key comes back as own input, and only then the program has it.
    HoldKeys();
    var before = _recorder.Moves;
    Assert.True(_handler.HandleKey(Hook(key)));
    Assert.Equal(before, _recorder.Moves);
    Assert.False(_handler.HandleKey(Own(key)));
    Assert.Equal(before + expected, _recorder.Moves);
  }

  [Theory]
  [InlineData(LeftShift, new byte[] { 0x12 }, true)]
  [InlineData(0xA4, new byte[] { 0x10 }, true)]
  [InlineData(RightShift, new byte[] { 0x11 }, true)]
  [InlineData(LeftCtrl, new byte[] { 0x10 }, true)]
  [InlineData(0x20, new byte[] { 0x5B }, true)]
  [InlineData(0x20, new byte[] { 0x5C, 0x10 }, true)]
  [InlineData(0x5B, new byte[] { }, true)]
  [InlineData(0xC0, new byte[] { }, true)]
  [InlineData(0x15, new byte[] { }, true)]
  [InlineData(0x1A, new byte[] { }, true)]
  [InlineData(LeftShift, new byte[] { }, false)]
  [InlineData(RightAlt, new byte[] { 0x11 }, false)]
  [InlineData(0x20, new byte[] { 0x10 }, false)]
  [InlineData(A, new byte[] { 0x10, 0x12 }, false)]
  [Trait("Requirement", "FR-70")]
  public void HandleKey_KeyThatCanSwitchTheLayout_IsAnnounced(byte key, byte[] down, bool isExpected)
  {
    _system.Down.UnionWith(down);

    // Windows switches at the press or at the release, depending on the keys.
    _handler.HandleKey(Hook(key));
    Assert.Equal(isExpected ? 1 : 0, _recorder.LayoutKeys);
    _handler.HandleKey(Hook(key, isDown: false));
    Assert.Equal(isExpected ? 2 : 0, _recorder.LayoutKeys);
  }

  [Fact]
  [Trait("Requirement", "FR-65")]
  [Trait("Requirement", "FR-70")]
  public void HandleKey_HeldLayoutKey_IsAnnouncedWhenWindowsGetsIt()
  {
    HoldKeys();

    Assert.True(_handler.HandleKey(Hook(0x5B)));
    Assert.Equal(0, _recorder.LayoutKeys);

    _handler.HandleKey(Own(0x5B));
    Assert.Equal(1, _recorder.LayoutKeys);
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void HandleRawMouse_Click_TellsThatTheFocusMayMove()
  {
    _handler.HandleRawMouse(new() { ButtonFlags = 0x0001 });
    _handler.HandleRawMouse(new() { ButtonFlags = 0x0002 });

    Assert.Equal(1, _recorder.Moves);
  }

  [Fact]
  [Trait("Requirement", "FR-65")]
  public void HandleKey_CtrlThatWindowsAddsToSentAltGr_IsNotHeld()
  {
    HoldKeys();

    Assert.False(_handler.HandleKey(Hook(LeftCtrl, 0x21D, isInjected: true)));
    Assert.True(_handler.HandleKey(Hook(LeftCtrl, 0x21D)));
  }

  [Fact]
  [Trait("Requirement", "FR-65")]
  public void HandleKey_InputOfAnotherProgram_IsHandledLikeKeys()
  {
    _handler.HandleKey(Hook(A, AScan, isInjected: true));
    _handler.HandleKey(Hook(A, AScan, isDown: false, isInjected: true));

    Assert.True(_handler.HandleKey(Hook(Pause, PauseScan, isInjected: true, marker: 1)));
  }

  [Fact]
  [Trait("Requirement", "FR-65")]
  public void HandleKey_CharacterWithoutKey_IsNeverHeldAndResetsTheBuffer()
  {
    Press(A, AScan);
    Assert.False(_handler.HandleKey(Hook(KeyTranslator.Packet, 0x44F, isInjected: true)));
    Assert.Equal([BufferResetReason.OtherKey], _recorder.Resets);

    HoldKeys();
    Assert.False(_handler.HandleKey(Hook(KeyTranslator.Packet, 0x44F, isInjected: true)));
    Assert.False(_handler.HandleKey(Hook(KeyTranslator.Packet, 0x44F, isDown: false, isInjected: true)));
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void HandleKey_EngineFails_PassesTheKeyAndResetsTheState()
  {
    Press(A, AScan);
    FailOnce(BufferResetReason.OtherKey);

    Assert.False(_handler.HandleKey(Hook(Escape)));

    Assert.Equal((InputProblem.HandlerFailed, typeof(InvalidTimeZoneException)), Assert.Single(_recorder.Problems));

    // The word is forgotten, and the hook still works.
    Press(Pause, PauseScan);
    Assert.Empty(_recorder.Requests);
    Press(0x20, 0x39);
    Press(B, BScan);
    Press(Pause, PauseScan);
    Assert.Single(_recorder.Requests);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Run_WorkFailsWhileKeysAreHeld_SendsTheKeys()
  {
    HoldKeys();
    Press(B, BScan);

    _handler.Run(_ => throw new InvalidTimeZoneException());

    // The release of the hotkey is not among them, because its press was swallowed.
    Assert.Equal(
      [(B, true), (B, false)], _recorder.Released.Select(key => (key.VirtualKey, key.IsDown)));
    Assert.Equal(typeof(InvalidTimeZoneException), Assert.Single(_recorder.Problems).Exception);
    Assert.Null(_handler.TimeToDeadline);
    Assert.False(Press(A, AScan));
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void HandleKey_ReleaseFailsToo_StillPasses()
  {
    HoldKeys();
    Press(B, BScan);
    _recorder.OnRelease = () => throw new InvalidOperationException();

    _handler.Run(_ => throw new InvalidTimeZoneException());

    Assert.Equal(2, _recorder.Problems.Count);
    Assert.False(Press(A, AScan));
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void CheckTime_WorkerIsLate_ReleasesTheKeys()
  {
    HoldKeys();
    Press(B, BScan);
    Assert.True(_handler.TimeToDeadline > TimeSpan.Zero);

    _time.Advance(500);
    _handler.CheckTime();

    Assert.Equal(2, _recorder.Released.Count);
    Assert.Null(_handler.TimeToDeadline);
  }

  [Theory]
  [InlineData(0x0001)]
  [InlineData(0x0004)]
  [InlineData(0x0010)]
  [InlineData(0x0040)]
  [InlineData(0x0100)]
  [Trait("Requirement", "FR-63")]
  public void HandleRawMouse_ButtonDown_ResetsTheBuffer(ushort button)
  {
    Press(A, AScan);

    _handler.HandleRawMouse(new() { ButtonFlags = button });

    Assert.Equal([BufferResetReason.Mouse], _recorder.Resets);
  }

  /// <summary>A drag in the window for a screenshot is one press, moves and a release.</summary>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  [Trait("Requirement", "FR-67")]
  [Trait("Requirement", "AL-4")]
  public void HandleRawMouse_DragWhileTheSnippingWindowHasTheFocus_CountsOnlyOutsideOfIt(bool isInside)
  {
    const nint snipping = 77;
    Press(A, AScan);
    Press(0x2C, 0x37);
    _handler.Run(engine => engine.ChangeFocus(
      new(new(snipping), FieldState.Text, "SnippingTool", ActiveLayout.Working(Language.English), IsSnippingWindow: true),
      _time.GetTimestamp()));
    _system.PointedWindow = isInside ? snipping : 5;

    _handler.HandleRawMouse(new() { ButtonFlags = 0x0001 });
    _handler.HandleRawMouse(new() { X = 50, Y = 50 });
    _handler.HandleRawMouse(new() { ButtonFlags = 0x0002 });

    Assert.Equal(isInside ? [] : [BufferResetReason.Focus], _recorder.Resets);
  }

  [Theory]
  [InlineData(0x0000)]
  [InlineData(0x0002)]
  [InlineData(0x0400)]
  [Trait("Requirement", "FR-63")]
  public void HandleRawMouse_MoveReleaseOrWheel_KeepsTheBuffer(ushort button)
  {
    Press(A, AScan);

    _handler.HandleRawMouse(new() { ButtonFlags = button, X = 1 });

    Assert.Empty(_recorder.Resets);
  }

  [Fact]
  [Trait("Requirement", "NFR-5")]
  public void HandleRawKey_HookSawTheKeys_DoesNothing()
  {
    for (var i = 0; i < 100; i++)
    {
      Press(A, AScan);
      PressRaw(A, AScan);
    }

    Assert.Equal(0, _system.Installs);
  }

  [Fact]
  [Trait("Requirement", "NFR-5")]
  public void HandleRawKey_HookIsGone_InstallsItAndForgetsTheText()
  {
    Press(A, AScan);
    PressRaw(A, AScan);

    PressRaw(B, BScan);

    Assert.Equal(1, _system.Installs);
    Assert.Equal(1, _recorder.Reinstalls);
    Assert.Empty(_recorder.Problems);
    Press(Pause, PauseScan);
    Assert.Empty(_recorder.Requests);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void HandleRawKey_HookIsGoneWhileKeysAreHeld_SendsThem()
  {
    HoldKeys();
    Press(B, BScan);

    // A key that is not among those that the hook saw.
    PressRaw(Escape, 0x01);

    Assert.Equal([B, B], _recorder.Released.Select(key => key.VirtualKey));
  }

  [Fact]
  [Trait("Requirement", "NFR-5")]
  public void HandleRawKey_HookCannotBeInstalled_ReportsAndTriesAgain()
  {
    _system.CanInstallHook = false;
    for (var i = 0; i < 10; i++)
    {
      PressRaw(A, AScan);
      _time.Advance(1000);
    }

    // After 0, 2, and 6 seconds; the next one would be after 14.
    Assert.Equal(3, _system.Installs);
    Assert.Equal(0, _recorder.Reinstalls);
    Assert.Equal(
      [InputProblem.HookNotInstalled, InputProblem.HookNotInstalled, InputProblem.HookNotInstalled, InputProblem.HookNotRecovering],
      _recorder.Problems.Select(entry => entry.Problem));
  }

  [Theory]
  [InlineData(true, true)]
  [InlineData(false, false)]
  [Trait("Requirement", "SEC-5")]
  public void HandleRawKey_OwnWindowOrOtherDesktop_DoesNotInstallTheHook(bool isOwnWindow, bool isDesktopActive)
  {
    _system.IsOwnWindowFocused = isOwnWindow;
    _system.IsDesktopActive = isDesktopActive;

    for (var i = 0; i < 10; i++)
    {
      PressRaw(A, AScan);
    }

    Assert.Equal(0, _system.Installs);
  }

  [Fact]
  [Trait("Requirement", "FR-65")]
  public void HandleRawKey_OwnInputAndFakeKeys_AreIgnored()
  {
    for (var i = 0; i < 10; i++)
    {
      _handler.HandleRawKey(Raw(A, AScan, marker: OwnInput.Marker));
      _handler.HandleRawKey(Raw(0xFF, 0x2A));
      _handler.HandleRawKey(Raw(0, 0xFF));
    }

    Assert.Equal(0, _system.Installs);
  }

  [Fact]
  [Trait("Requirement", "FR-30")]
  public void HandleRawKey_KeyWasReleasedInAnOwnWindow_IsNoRepetitionAfterwards()
  {
    Press(A, AScan);
    _handler.HandleKey(Hook(Pause, PauseScan));
    Answer(InputOutcome.Completed);
    _system.IsOwnWindowFocused = true;
    _handler.HandleRawKey(Raw(Pause, PauseScan, isDown: false));

    // A repeated hotkey does nothing.
    _handler.HandleKey(Hook(Pause, PauseScan));

    Assert.Single(_recorder.Requests);
  }

  [Fact]
  [Trait("Requirement", "SEC-5")]
  public void InterruptSession_TypedWord_IsForgottenAndTheWatchdogStartsAgain()
  {
    Press(A, AScan);
    _handler.HandleRawKey(Raw(B, BScan));

    _handler.InterruptSession();
    _handler.HandleRawKey(Raw(B, BScan));

    Assert.Equal([BufferResetReason.SessionLock], _recorder.Resets);
    Assert.Equal(0, _system.Installs);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Stop_KeysAreHeld_SendsThemAndPassesEverything()
  {
    HoldKeys();
    Press(B, BScan);

    // A key that arrives while the others are sent.
    var isHeldMeanwhile = true;
    _recorder.OnRelease = () => isHeldMeanwhile = _handler.HandleKey(Hook(Pause, PauseScan));
    _handler.Stop();
    _handler.Stop();

    Assert.Equal([B, B], _recorder.Released.Select(key => key.VirtualKey));
    Assert.False(isHeldMeanwhile);
    Assert.False(Press(A, AScan));
    Assert.False(Press(Pause, PauseScan));
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Stop_ReleaseOfShiftIsHeld_SendsIt()
  {
    // The program got the press of Shift, so without the release Shift would stay down.
    _handler.HandleKey(Hook(LeftShift, 0x2A));
    _system.Down.Add(LeftShift);
    Assert.True(_handler.HandleKey(Hook(Pause, PauseScan)));
    Assert.True(_handler.HandleKey(Hook(Pause, PauseScan, isDown: false)));
    Assert.True(_handler.HandleKey(Hook(LeftShift, 0x2A, isDown: false)));

    _handler.Stop();

    var key = Assert.Single(_recorder.Released);
    Assert.Equal((LeftShift, false), (key.VirtualKey, key.IsDown));
  }

  [Fact]
  [Trait("Requirement", "NFR-1")]
  public void HandleKey_OrdinaryKey_DoesNotAllocate() =>
    Allocations.AssertNone(() =>
    {
      Press(A, AScan);
      PressRaw(A, AScan);
      Press(0x20, 0x39);
      PressRaw(0x20, 0x39);
      Press(0x08, 0x0E);
      PressRaw(0x08, 0x0E);
      _handler.HandleRawMouse(new() { X = 1 });
    });

  [Fact]
  [Trait("Requirement", "NFR-1")]
  public void HandleKey_WithListener_RecordsOnlyTheDuration()
  {
    var durations = new List<double>();
    var tags = 0;
    using var listener = Listen<double>("keyboardswitcher.hook.duration", (value, count) =>
    {
      durations.Add(value);
      tags += count;
    });

    _handler.WarmUp();
    _handler.HandleKey(Own(A, AScan));
    Press(A, AScan);

    Assert.Equal([0, 0], durations);
    Assert.Equal(0, tags);
  }

  [Fact]
  [Trait("Requirement", "NFR-5")]
  public void HandleRawKey_HookIsGone_CountsTheReinstall()
  {
    var reinstalls = 0L;
    using var listener = Listen<long>("keyboardswitcher.hook.reinstalls", (value, _) => reinstalls += value);

    PressRaw(A, AScan);

    Assert.Equal(1, reinstalls);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void HandleKey_ListenerOfTheMetricsFails_KeepsTheDecision()
  {
    Press(A, AScan);
    using var listener = Listen<double>(
      "keyboardswitcher.hook.duration", (_, _) => throw new InvalidOperationException());

    Assert.True(_handler.HandleKey(Hook(Pause, PauseScan)));
    Assert.Equal(InputProblem.HandlerFailed, Assert.Single(_recorder.Problems).Problem);
  }

  [Fact]
  [Trait("Requirement", "NFR-1")]
  public void WarmUp_TypedWord_ChangesNothing()
  {
    Press(A, AScan);
    _handler.WarmUp();

    Assert.Empty(_recorder.Resets);
    Assert.True(Press(Pause, PauseScan));
  }

  private MeterListener Listen<T>(string name, Action<T, int> onMeasurement)
    where T : struct
  {
    var listener = new MeterListener
    {
      InstrumentPublished = (instrument, self) =>
      {
        if (instrument.Meter == _metrics.Meter && instrument.Name == name)
        {
          self.EnableMeasurementEvents(instrument);
        }
      },
    };
    listener.SetMeasurementEventCallback<T>((_, value, tags, _) => onMeasurement(value, tags.Length));
    listener.Start();
    return listener;
  }

  /// <returns>Whether the press was swallowed.</returns>
  private bool Press(byte virtualKey, byte scanCode)
  {
    var isHeld = _handler.HandleKey(Hook(virtualKey, scanCode));
    var isReleaseHeld = _handler.HandleKey(Hook(virtualKey, scanCode, isDown: false));

    // Not Assert.Equal, which allocates.
    Assert.True(isHeld == isReleaseHeld);
    return isHeld;
  }

  private void PressRaw(byte virtualKey, byte scanCode)
  {
    _handler.HandleRawKey(Raw(virtualKey, scanCode));
    _handler.HandleRawKey(Raw(virtualKey, scanCode, isDown: false));
  }

  /// <summary>Starts a correction that nobody finishes.</summary>
  private void HoldKeys()
  {
    Press(0x20, 0x39);
    Press(A, AScan);
    Assert.True(Press(Pause, PauseScan));
  }

  private void Answer(InputOutcome outcome)
  {
    Assert.True(_recorder.Requests.TryTake(out var request));
    request.TryBegin();
    _handler.Run(engine => engine.Complete(request, outcome));
  }

  // The type is one that nothing else throws.
  private void FailOnce(BufferResetReason when) => _recorder.OnReset = reason =>
  {
    if (reason == when)
    {
      _recorder.OnReset = _ => { };
      throw new InvalidTimeZoneException();
    }
  };
}
