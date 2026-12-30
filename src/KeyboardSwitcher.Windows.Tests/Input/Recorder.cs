using System.Collections.Concurrent;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Tests.Layouts;
using KeyboardSwitcher.Windows.Input;

namespace KeyboardSwitcher.Windows.Tests.Input;

/// <summary>Creates a real engine for a text field and records what it asks for and what is reported.</summary>
internal sealed class Recorder : ICorrectionCommands, ICorrectionEvents, IInputEvents
{
  public Recorder(TimeProvider time)
  {
    Engine = new(new(AppSettings.Default, StandardLayouts.Both, corrector: null), this, this, time);
    Engine.ChangeFocus(
      new(new(1), FieldState.Text, "test", ActiveLayout.Working(Language.English)), time.GetTimestamp());
  }

  public CorrectionEngine Engine { get; }

  /// <summary>The requests that hold the keys. The tests answer them.</summary>
  public BlockingCollection<InputRequest> Requests { get; } = [];

  public ConcurrentQueue<KeyEvent> Released { get; } = [];

  public ConcurrentQueue<BufferResetReason> Resets { get; } = [];

  public ConcurrentQueue<(InputProblem Problem, Type? Exception)> Problems { get; } = [];

  public int Reinstalls { get; private set; }

  /// <summary>How often the focus could move.</summary>
  public int Moves { get; private set; }

  /// <summary>How often the layout could change.</summary>
  public int LayoutKeys { get; private set; }

  /// <summary>Called at every reset of the buffer, for example to simulate an error inside the engine.</summary>
  public Action<BufferResetReason> OnReset { get; set; } = _ => { };

  /// <summary>
  /// Called for every released key. Tests with a real keyboard have to send it: the hook swallowed the event, so without
  /// it the key stays down for Windows.
  /// </summary>
  public Action<KeyEvent> SendKey { get; set; } = _ => { };

  /// <summary>Called when keys are released.</summary>
  public Action OnRelease { get; set; } = () => { };

  public void Replace(ReplacementRequest request) => Requests.Add(request);

  public void ConvertSelection(SelectionRequest request) => Requests.Add(request);

  public void Replay(ReplayRequest request) => Requests.Add(request);

  public void Release(ReadOnlyMemory<KeyEvent> keys)
  {
    foreach (var key in keys.ToArray())
    {
      Released.Enqueue(key);
      SendKey(key);
    }

    OnRelease();
  }

  public void AskAboutCursor(long question)
  {
  }

  public void OfferRule(RuleOffer offer)
  {
  }

  public void OnDecision(DecisionReport report)
  {
  }

  public void OnCorrection(CorrectionReport report)
  {
  }

  public void OnBufferReset(BufferResetReason reason)
  {
    Resets.Enqueue(reason);
    OnReset(reason);
  }

  public void OnObstaclesChanged(AutoCorrectionObstacles obstacles)
  {
  }

  public void OnHookReinstalled() => Reinstalls++;

  public void OnFocusMayMove() => Moves++;

  public void OnLayoutMayChange() => LayoutKeys++;

  public void OnProblem(InputProblem problem, Type? exceptionType) => Problems.Enqueue((problem, exceptionType));
}
