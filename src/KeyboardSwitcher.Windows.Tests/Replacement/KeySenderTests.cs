using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Tests.Correction;
using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Replacement;
using KeyboardSwitcher.Windows.Tests.Layouts;
using static KeyboardSwitcher.Windows.Tests.Replacement.ReplacementDesk;

namespace KeyboardSwitcher.Windows.Tests.Replacement;

/// <summary>Held keys on their way back to the program.</summary>
public sealed class KeySenderTests : IDisposable
{
  private const byte Y = 0x59;
  private const byte Z = 0x5A;
  private const byte YScan = 0x15;

  private readonly FakeProgram _program = new(new FakeTime());

  public void Dispose() => _program.Dispose();

  [Fact]
  [Trait("Requirement", "FR-13")]
  public void Replay_KeysOfAllKinds_KeepOrderPlaceAndDirection()
  {
    var desk = new ReplacementDesk();
    desk.Type("ghbdtn ");
    desk.Send(0x27, isDown: true, 0x4D, isExtended: true);
    desk.Send(0x27, isDown: true, 0x4D, isExtended: true);
    desk.Send(0x27, isDown: false, 0x4D, isExtended: true);
    desk.Send(Shift, isDown: true, 0x2A);

    desk.RunWorker();

    var replayed = desk.Program.Events[^4..];
    Assert.Equal(["+27", "+27", "-27", "+A0"], desk.Program.Calls[^1][^4..]);
    Assert.All(replayed[..3], key => Assert.Equal((0x4D, 1u), (key.ScanCode, key.Flags & User32.SendExtended)));
    Assert.Equal((0x2A, 0u), (replayed[3].ScanCode, replayed[3].Flags));
    Assert.False(desk.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  public void Replay_AltGrWithItsCtrl_IsReplayedInPairs()
  {
    var desk = new ReplacementDesk();
    desk.Type("ghbdtn ");
    desk.Send(Ctrl, isDown: true, 0x1D);
    desk.Send(RightAlt, isDown: true, 0x38, isExtended: true);
    desk.Press(0x38, 0x09);
    desk.Send(Ctrl, isDown: false, 0x1D);
    desk.Send(RightAlt, isDown: false, 0x38, isExtended: true);

    desk.RunWorker();

    Assert.Equal(["+A2", "+A5", "+38", "-38", "-A2", "-A5"], desk.Program.Calls[^1][^6..]);
    Assert.False(desk.AreKeysStuck);
  }

  /// <summary>
  /// The order of a failed input test: the right Alt is pressed in the English layout, and it is replayed when the
  /// window is Russian already, but Windows does not add the Ctrl of AltGr yet.
  /// </summary>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  [Trait("Requirement", "FR-13")]
  public void Replay_AltGrPressedBeforeTheLayoutChanged_TypesItsCharacter(bool isCtrlAdded)
  {
    var desk = new ReplacementDesk();
    desk.Program.IsCtrlAddedToAltGr = isCtrlAdded;
    desk.Type("ghbdtn ");
    desk.Send(RightAlt, isDown: true, 0x38, isExtended: true);
    desk.Press(0x38, 0x09);
    desk.Send(RightAlt, isDown: false, 0x38, isExtended: true);
    desk.Type(" ");

    desk.RunWorker();

    Assert.Equal("привет ₽ ", desk.Program.Screen);
    Assert.False(desk.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  public void Replay_AltGrIsReleasedAfterTheCorrection_TypesItsCharacterAndLeavesNoKeyDown()
  {
    var desk = new ReplacementDesk();
    desk.Program.IsCtrlAddedToAltGr = false;
    desk.Type("ghbdtn ");
    desk.Send(RightAlt, isDown: true, 0x38, isExtended: true);
    desk.Press(0x38, 0x09);
    desk.RunWorker();

    desk.Program.IsCtrlAddedToAltGr = true;
    desk.Send(RightAlt, isDown: false, 0x38, isExtended: true);

    Assert.Equal("привет ₽", desk.Program.Screen);
    Assert.False(desk.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  public void SendUserKeys_RightAltInALayoutWithoutAltGr_StaysAlt()
  {
    Send(new KeyEvent(new(0x38, IsExtended: true), RightAlt));

    Assert.Equal(["+A5"], _program.Calls[0]);
  }

  [Fact]
  [Trait("Requirement", "FR-4")]
  public void SendUserKeys_LayoutChangedMeanwhile_UseTheCodesOfTheNewOne()
  {
    _program.VirtualKeys[(FakeLayoutSystem.Russian, YScan)] = Z;
    _program.Layout = FakeLayoutSystem.Russian;

    Send(Key(Y, YScan), Key(Y, YScan, isDown: false));

    Assert.Equal(["+5A", "-5A"], _program.Calls[0]);
    Assert.Empty(_program.Down);
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  public void SendUserKeys_PressReachedTheProgramBefore_ReleasesTheSameKey()
  {
    _program.Receive(new() { VirtualKey = Y, ScanCode = YScan });
    _program.VirtualKeys[(FakeLayoutSystem.Russian, YScan)] = Z;
    _program.Layout = FakeLayoutSystem.Russian;

    Send(Key(Y, YScan, isDown: false));

    Assert.Empty(_program.Down);
  }

  [Theory]
  [InlineData(0x60, 0x52)]
  [InlineData(0x2D, 0x52)]
  [InlineData(0x41, 0)]
  [Trait("Requirement", "FR-13")]
  public void SendUserKeys_KeypadAndKeysWithoutAPlace_KeepTheirCodes(byte virtualKey, byte scanCode)
  {
    Send(Key(virtualKey, scanCode));

    Assert.Equal([$"+{virtualKey:X2}"], _program.Calls[0]);
  }

  [Theory]
  [InlineData(Pause, 0x46, true, HotkeyModifiers.Ctrl, 0x03)]
  [InlineData(Pause, 0x45, false, HotkeyModifiers.None, Pause)]
  [InlineData(0x91, 0x46, false, HotkeyModifiers.Ctrl, 0x03)]
  [InlineData(0x91, 0x46, false, HotkeyModifiers.None, 0x91)]
  [InlineData(0x90, 0x45, true, HotkeyModifiers.Ctrl, Pause)]
  [Trait("Requirement", "FR-33")]
  public void SendUserKeys_KeysThatChangeWithCtrl_AreWhatWindowsSends(
    byte virtualKey, byte scanCode, bool isExtended, HotkeyModifiers modifiers, byte expected)
  {
    // A console stops its program only for the code 03.
    Send(new KeyEvent(new(scanCode, isExtended), virtualKey, Modifiers: modifiers));

    Assert.Equal([$"+{expected:X2}"], _program.Calls[0]);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Replay_InputIsBlockedForAMoment_TriesAgain()
  {
    var desk = new ReplacementDesk();
    desk.Program.Accepted.Enqueue(int.MaxValue);
    desk.Program.Accepted.Enqueue(1);
    desk.Program.Accepted.Enqueue(0);
    desk.Program.Accepted.Enqueue(0);

    desk.Type("ghbdtn rfr");
    desk.RunWorker();

    Assert.Equal("привет как", desk.Program.Screen);
    Assert.Empty(desk.Problems);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Replay_InputStaysBlocked_EndsAndIsReported()
  {
    var desk = new ReplacementDesk();
    desk.Program.Accepted.Enqueue(int.MaxValue);
    for (var i = 0; i < 1000; i++)
    {
      desk.Program.Accepted.Enqueue(0);
    }

    desk.Type("ghbdtn rfr");
    desk.RunWorker();

    Assert.Equal(InputOutcome.InputBlocked, desk.Outcomes[^1]);
    Assert.Equal((ReplacementProblem.KeysLost, null), Assert.Single(desk.Problems));
    Assert.False(desk.Engine.IsHolding);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Replay_EngineGaveUp_DoesNotSendTheKeysTwice()
  {
    var desk = new ReplacementDesk();
    desk.Type("ghbdtn rfr");
    desk.RunNext();

    // The engine sends the keys itself while the replay waits for the worker.
    desk.GiveUp();
    Assert.Equal("привет как", desk.Program.Screen);
    desk.RunWorker();

    Assert.Equal("привет как", desk.Program.Screen);
    Assert.Equal(InputOutcome.Failed, desk.Outcomes[^1]);
    Assert.False(desk.AreKeysStuck);
  }

  private static KeyEvent Key(byte virtualKey, byte scanCode, bool isDown = true) =>
    new(new(scanCode), virtualKey, isDown);

  private void Send(params KeyEvent[] keys) =>
    Assert.True(new KeySender(_program, new ReplacementDesk().Layouts).SendUserKeys(keys));
}
