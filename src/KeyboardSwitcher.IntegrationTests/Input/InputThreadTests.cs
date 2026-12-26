using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Tests.Input;

namespace KeyboardSwitcher.IntegrationTests.Input;

/// <summary>
/// The real hook and Raw Input with emulated keys. The hotkey for the last word is the probe: the text of its request
/// shows which keys reached the engine and with which modifiers.
/// </summary>
/// <remarks>All tests are explicit, see the project file.</remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
[Trait("Part", "3")]
public sealed class InputThreadTests : IDisposable
{
  private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

  private readonly InputDesktop _desktop;
  private readonly InputSystem _system = new();
  private readonly Recorder _recorder = new(TimeProvider.System);
  private readonly InputThread _thread;

  public InputThreadTests(InputDesktop desktop)
  {
    // Before the hook starts, so that the engine does not see the probe key.
    desktop.Prepare();
    _desktop = desktop;
    _thread = new(_recorder.Engine, _recorder, _recorder, TimeProvider.System, _system);

    // Without this the release of Ctrl after Ctrl+Pause would be lost, and Ctrl would stay down.
    _recorder.SendKey = TestInput.Replay;
    _thread.Start();
  }

  public void Dispose()
  {
    _thread.Dispose();
    _desktop.AssertClean(_system);
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-30")]
  public void Hook_WordAndHotkey_ReachProgramAndEngine()
  {
    TestInput.Type("ghbdtn");
    TestInput.Press(TestInput.Pause);

    Assert.Equal("привет", TakeReplacement().Text);
    _desktop.AssertText("ghbdtn");
    Assert.Empty(_recorder.Problems);
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-65")]
  public void Hook_OwnInput_ReachesOnlyTheProgram()
  {
    TestInput.Type("a");
    TestInput.Type("bc", OwnInput.Marker);
    TestInput.Press(TestInput.Pause);

    Assert.Equal("ф", TakeReplacement().Text);
    _desktop.AssertText("abc");
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-12")]
  public void Hook_ShiftAndCapsLock_AreTheStateOfTheKeyboard()
  {
    TestInput.Send(TestInput.Shift, isDown: true);
    TestInput.Type("a");
    TestInput.Send(TestInput.Shift, isDown: false);
    TestInput.Type("a");
    TestInput.Press(TestInput.CapsLock);
    try
    {
      TestInput.Type("a");
      TestInput.Press(TestInput.Pause);

      Assert.Equal("ФфФ", TakeReplacement().Text);
      _desktop.AssertText("AaA");
    }
    finally
    {
      TestInput.Press(TestInput.CapsLock, OwnInput.Marker);
    }
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-33")]
  public void Hook_CtrlPause_IsTheHotkeyForTheSelection()
  {
    TestInput.Send(TestInput.Ctrl, isDown: true);
    TestInput.PressBreak();
    TestInput.Send(TestInput.Ctrl, isDown: false);

    Assert.IsType<SelectionRequest>(TakeRequest());
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-63")]
  public void RawInput_Click_ResetsTheBuffer()
  {
    TestInput.Type("a");

    TestInput.Click(_desktop.Window);

    Assert.True(InputDesktop.WaitFor(() => _recorder.Resets.Contains(BufferResetReason.Mouse)));
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "NFR-5")]
  public void Watchdog_HookWorks_LeavesItAlone()
  {
    var keys = string.Concat(Enumerable.Repeat("abc ", 25));
    TestInput.Type(keys);
    _desktop.AssertText(keys);

    // Raw Input keeps its order, so after the click it has reported all keys.
    TestInput.Click(_desktop.Window);
    Assert.True(InputDesktop.WaitFor(() => _recorder.Resets.Contains(BufferResetReason.Mouse)));

    Assert.Equal(0, _recorder.Reinstalls);
    Assert.Empty(_recorder.Problems);
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "NFR-5")]
  public void Watchdog_HookWasRemoved_InstallsItAgain()
  {
    // Windows does the same when the hook is too slow, and tells nobody.
    using var removed = new ManualResetEventSlim();
    _thread.Post(_ =>
    {
      _system.RemoveHook();
      removed.Set();
    });
    Assert.True(removed.Wait(Patience, TestContext.Current.CancellationToken));

    TestInput.Type("a");
    Assert.True(InputDesktop.WaitFor(() => _recorder.Reinstalls == 1));
    TestInput.Type(" b");
    TestInput.Press(TestInput.Pause);

    Assert.Equal("и", TakeReplacement().Text);
    _desktop.AssertText("a b");
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "NFR-6")]
  public void Timer_NobodyAnswers_ReleasesTheKeys()
  {
    TestInput.Type("a");
    TestInput.Press(TestInput.Pause);
    TestInput.Type("b");

    Assert.True(InputDesktop.WaitFor(() => _recorder.Released.Count == 2));
    TestInput.Type("c");

    // The hook swallowed the key, or it would be there twice.
    _desktop.AssertText("abc");
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "NFR-6")]
  public void Dispose_Afterwards_KeysPassWithoutTheHook()
  {
    _thread.Dispose();

    TestInput.Type("a");
    TestInput.Press(TestInput.Pause);

    _desktop.AssertText("a");
    Assert.Empty(_recorder.Requests);
  }

  private InputRequest TakeRequest()
  {
    Assert.True(_recorder.Requests.TryTake(out var request, Patience), "The engine did not get the hotkey.");
    return request;
  }

  private ReplacementRequest TakeReplacement() => Assert.IsType<ReplacementRequest>(TakeRequest());
}
