using System.Collections.Concurrent;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Tests.Correction;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Replacement;
using KeyboardSwitcher.Windows.Tests.Input;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.Windows.Tests.Replacement;

/// <summary>The real thread. The hotkey of the engine makes the requests, and nothing is sent to Windows.</summary>
public sealed class ReplacementThreadTests : IDisposable, IReplacementEvents
{
  private const byte A = 0x41;
  private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

  private readonly Recorder _recorder = new(TimeProvider.System);
  private readonly FakeProgram _program = new(new FakeTime());
  private readonly BlockingCollection<Action<CorrectionEngine>> _posted = [];
  private readonly ConcurrentQueue<(ReplacementProblem Problem, Type? Exception)> _problems = [];
  private readonly ReplacementThread _thread;
  private Action _onProblem = () => { };

  public ReplacementThreadTests() => _thread = new(
    new LayoutReader(
      LayoutSettings.Default,
      TimeProvider.System,
      FakeLayoutSystem.With(FakeLayoutSystem.English, FakeLayoutSystem.Russian)),
    () => new(new(FakeProgram.Window), FieldState.Text, "test", ActiveLayout.Working(Language.English)),
    this,
    TimeProvider.System,
    _program);

  public void Dispose() => _thread.Dispose();

  void IReplacementEvents.OnProblem(ReplacementProblem problem, Type? exceptionType)
  {
    _problems.Enqueue((problem, exceptionType));
    _onProblem();
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  public void Replace_ThenReplay_ReportsToTheEngine()
  {
    Start();
    _thread.Replace(HoldKeys());

    RunPosted();
    _thread.Replay(Assert.IsType<ReplayRequest>(_recorder.Requests.Take(TestContext.Current.CancellationToken)));
    RunPosted();

    Assert.Equal("фв", _program.Screen);
    Assert.False(_recorder.Engine.IsHolding);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Release_WorkerHangs_DoesNotWaitForIt()
  {
    using var isHanging = new ManualResetEventSlim();
    using var mayGoOn = new ManualResetEventSlim();
    _program.OnWait = _ =>
    {
      isHanging.Set();
      mayGoOn.Wait(Patience);
    };
    Start();
    _thread.Replace(HoldKeys());
    Assert.True(isHanging.Wait(Patience, TestContext.Current.CancellationToken));

    _thread.Release(new KeyEvent[] { new(new(0x20), 0x44) });

    Assert.Equal(["+44"], _program.Calls[^1]);
    Assert.Empty(_posted);
    mayGoOn.Set();
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Release_WindowsAcceptsNothing_IsReportedAndDoesNotThrow()
  {
    _program.Accepted.Enqueue(0);
    _onProblem = () => throw new InvalidTimeZoneException();

    _thread.Release(new KeyEvent[] { new(new(0x20), 0x44) });
    _program.OnSend = () => throw new InvalidTimeZoneException();
    _thread.Release(new KeyEvent[] { new(new(0x20), 0x44) });

    Assert.Equal(
      [(ReplacementProblem.KeysLost, null), (ReplacementProblem.WorkerFailed, typeof(InvalidTimeZoneException))],
      _problems);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Run_ReceiverOfTheResultFails_KeepsTheThread()
  {
    var calls = 0;
    _thread.Start(work =>
    {
      if (++calls == 1)
      {
        throw new InvalidTimeZoneException();
      }

      _posted.Add(work);
      return true;
    });
    var request = HoldKeys();

    _thread.Replace(request);
    _thread.Replace(request);

    Assert.True(_posted.TryTake(out _, Patience));
    Assert.Equal((ReplacementProblem.WorkerFailed, typeof(InvalidTimeZoneException)), Assert.Single(_problems));
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Dispose_WorkIsWaiting_FinishesIt()
  {
    Start();
    _thread.Replace(HoldKeys());

    _thread.Dispose();
    _thread.Dispose();

    Assert.Equal("ф", _program.Screen);
    Assert.Single(_posted);
    Assert.True(_program.IsDisposed);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Dispose_Afterwards_TheEngineLosesNoKey()
  {
    Start();
    _thread.Dispose();

    // The replacement fails at once, and the keys are sent without the thread.
    _thread.Replace(HoldKeys());
    RunPosted();
    _thread.Replay(Assert.IsType<ReplayRequest>(_recorder.Requests.Take(TestContext.Current.CancellationToken)));
    RunPosted();

    Assert.Equal("ad", _program.Screen);
    Assert.False(_recorder.Engine.IsHolding);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Dispose_NeverStarted_Works()
  {
    _thread.Dispose();

    Assert.True(_program.IsDisposed);
    Assert.Throws<ObjectDisposedException>(Start);
  }

  private void Start() => _thread.Start(work =>
  {
    _posted.Add(work, TestContext.Current.CancellationToken);
    return true;
  });

  /// <summary>Types "a", presses the hotkey and then "d", which the engine holds.</summary>
  private ReplacementRequest HoldKeys()
  {
    var key = new KeyEvent(new(0x1E), A);
    Assert.Equal(KeyAction.Pass, _recorder.Engine.ProcessKey(key));
    _program.Receive(new() { VirtualKey = A, ScanCode = 0x1E });
    _recorder.Engine.ProcessKey(key with { IsDown = false });
    _program.Receive(new() { VirtualKey = A, ScanCode = 0x1E, Flags = 0x2 });
    Assert.Equal(KeyAction.Hold, _recorder.Engine.ProcessKey(new(new(0x45), 0x13)));
    Assert.Equal(KeyAction.Hold, _recorder.Engine.ProcessKey(new(new(0x20), 0x44)));
    return Assert.IsType<ReplacementRequest>(_recorder.Requests.Take(TestContext.Current.CancellationToken));
  }

  private void RunPosted()
  {
    Assert.True(_posted.TryTake(out var work, Patience));
    work(_recorder.Engine);
  }
}
