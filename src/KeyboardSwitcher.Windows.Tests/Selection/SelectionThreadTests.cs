using System.Collections.Concurrent;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Tests.Correction;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Replacement;
using KeyboardSwitcher.Windows.Selection;
using KeyboardSwitcher.Windows.Tests.Input;
using KeyboardSwitcher.Windows.Tests.Layouts;
using KeyboardSwitcher.Windows.Tests.Replacement;
using static KeyboardSwitcher.Windows.Tests.Selection.FakeClipboard;

namespace KeyboardSwitcher.Windows.Tests.Selection;

/// <summary>The real thread with a clipboard that is not real. The hotkey of the engine makes the requests.</summary>
public sealed class SelectionThreadTests : IDisposable, IReplacementEvents
{
  private readonly FakeTime _time = new();
  private readonly Recorder _recorder;
  private readonly FakeProgram _program;
  private readonly FakeClipboard _clipboard;
  private readonly BlockingCollection<Action<CorrectionEngine>> _posted = [];
  private readonly ConcurrentQueue<(ReplacementProblem Problem, Type? Exception)> _problems = [];
  private readonly SelectionThread _thread;

  public SelectionThreadTests()
  {
    _recorder = new(_time);
    _program = new(_time);
    _clipboard = new(_time) { Selected = "ghbdtn" };
    _program.OnControlKey = _clipboard.PressControlKey;
    _clipboard.Set(Party.User, (Text, Encode("old")));
    _thread = Create(_clipboard);
  }

  public void Dispose() => _thread.Dispose();

  void IReplacementEvents.OnProblem(ReplacementProblem problem, Type? exceptionType) =>
    _problems.Enqueue((problem, exceptionType));

  [Fact]
  [Trait("Requirement", "FR-33")]
  public void ConvertSelection_Started_ReportsToTheEngine()
  {
    Start(_thread);

    _thread.ConvertSelection(PressHotkey());
    RunPosted();

    Assert.Equal(["привет"], _clipboard.Pasted);
    Assert.False(_recorder.Engine.IsHolding);
    Assert.Empty(_problems);
  }

  [Fact]
  [Trait("Requirement", "FR-34")]
  public void Dispose_ProgramHasNotPastedYet_RestoresTheClipboardAtOnce()
  {
    using var isPasteSent = new ManualResetEventSlim();
    using var mayGoOn = new ManualResetEventSlim();
    _clipboard.PasteTime = null;
    _program.OnControlKey = key =>
    {
      _clipboard.PressControlKey(key);
      if (key == 0x56)
      {
        isPasteSent.Set();
      }
    };
    _program.OnWait = _ =>
    {
      if (isPasteSent.IsSet)
      {
        // Not faster than the real clock: the restoring must come from the end and not from a time limit.
        mayGoOn.Wait(Guard.Time);
        Thread.Sleep(1);
      }
    };
    Start(_thread);
    var request = PressHotkey();
    _thread.ConvertSelection(request);
    Assert.True(isPasteSent.Wait(Guard.Time, TestContext.Current.CancellationToken));

    // The engine gives its requests up when it ends.
    _recorder.Engine.Recover();
    mayGoOn.Set();
    Guard.Dispose(_thread, () => _program.IsDisposed);

    Assert.Equal("old", _clipboard.CurrentText);
    Assert.True(_clipboard.IsDisposed);
    Assert.True(_program.IsDisposed);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void ConvertSelection_AfterTheEnd_FailsAtOnce()
  {
    Start(_thread);
    _thread.Dispose();
    _thread.Dispose();

    _thread.ConvertSelection(PressHotkey());
    RunPosted();

    Assert.False(_recorder.Engine.IsHolding);
    Assert.Empty(_clipboard.Pasted);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Start_NoWindow_IsReportedAndTheRequestsEnd()
  {
    var clipboard = new FakeClipboard(_time) { StartError = new InvalidTimeZoneException(), LockedUntil = long.MaxValue };
    using var thread = Create(clipboard);
    Start(thread);

    thread.ConvertSelection(PressHotkey());
    RunPosted();

    Assert.Equal((ReplacementProblem.ClipboardUnavailable, typeof(InvalidTimeZoneException)), Assert.Single(_problems));
    Assert.False(_recorder.Engine.IsHolding);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Dispose_NeverStarted_Works()
  {
    _thread.Dispose();

    Assert.True(_clipboard.IsDisposed);
    Assert.Throws<ObjectDisposedException>(() => Start(_thread));
  }

  private SelectionThread Create(FakeClipboard clipboard) => new(
    new LayoutReader(
      LayoutSettings.Default,
      _time,
      FakeLayoutSystem.With(FakeLayoutSystem.English, FakeLayoutSystem.Russian)),
    () => new(new(FakeProgram.Window), FieldState.Text, "test", ActiveLayout.Working(Language.English)),
    this,
    _time,
    _program,
    clipboard);

  private void Start(SelectionThread thread) => thread.Start(work =>
  {
    _posted.Add(work, TestContext.Current.CancellationToken);
    return true;
  });

  private SelectionRequest PressHotkey()
  {
    var key = new KeyEvent(new(0x46, IsExtended: true), 0x13, Modifiers: HotkeyModifiers.Ctrl);
    Assert.Equal(KeyAction.Hold, _recorder.Engine.ProcessKey(key));
    return Assert.IsType<SelectionRequest>(_recorder.Requests.Take(TestContext.Current.CancellationToken));
  }

  private void RunPosted()
  {
    Assert.True(_posted.TryTake(out var work, Guard.Time));
    work(_recorder.Engine);
  }
}
