using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.App.Running;

/// <summary>
/// Types some words into an engine of its own, so that the code of a decision is compiled before the first key of the
/// user. The first decision takes up to 50 ms otherwise, and the hook holds the keyboard for that time (NFR-1).
/// </summary>
internal sealed class EngineWarmUp : ICorrectionCommands, ICorrectionEvents
{
  private const byte Space = 0x20;
  private const byte Pause = 0x13;

  // The first word is corrected, the second one is not, and the third one is corrected back.
  private static readonly string[] Words = ["ghbdtn", "rfr", "hello"];

  private readonly Queue<InputRequest> _requests = [];
  private readonly WorkingLayouts _layouts;
  private readonly CorrectionEngine _engine;

  private EngineWarmUp(EngineConfiguration configuration, WorkingLayouts layouts, TimeProvider time)
  {
    _layouts = layouts;
    _engine = new(configuration, this, this, time);
    _engine.ChangeFocus(
      new(new(1), FieldState.Text, null, ActiveLayout.Working(Language.English)), time.GetTimestamp());
  }

  /// <summary>How many corrections were made.</summary>
  public int Corrections { get; private set; }

  /// <summary>Does the work. Without working layouts there is nothing to decide.</summary>
  /// <param name="configuration">The configuration of the real engine. It cannot change, so both can use it.</param>
  /// <param name="time">The clock.</param>
  public static EngineWarmUp? Run(EngineConfiguration configuration, TimeProvider time)
  {
    if (configuration.Layouts is not { } layouts)
    {
      return null;
    }

    var warmUp = new EngineWarmUp(configuration, layouts, time);
    foreach (var word in Words)
    {
      warmUp.Type(word);
    }

    warmUp.Press(default, Pause);
    return warmUp;
  }

  public void Replace(ReplacementRequest request) => _requests.Enqueue(request);

  public void ConvertSelection(SelectionRequest request) => _requests.Enqueue(request);

  public void Replay(ReplayRequest request) => _requests.Enqueue(request);

  public void Release(ReadOnlyMemory<KeyEvent> keys)
  {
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

  public void OnCorrection(CorrectionReport report) => Corrections++;

  public void OnBufferReset(BufferResetReason reason)
  {
  }

  public void OnObstaclesChanged(AutoCorrectionObstacles obstacles)
  {
  }

  private void Type(string word)
  {
    foreach (var letter in word)
    {
      if (_layouts.English.TryGetStroke(letter, out var stroke))
      {
        Press(stroke.Key, (byte)char.ToUpperInvariant(letter));
      }
    }

    if (_layouts.English.TryGetStroke(' ', out var space))
    {
      Press(space.Key, Space);
    }
  }

  private void Press(PhysicalKey key, byte virtualKey)
  {
    _engine.ProcessKey(new(key, virtualKey));
    Answer();
    _engine.ProcessKey(new(key, virtualKey, IsDown: false));
    Answer();
  }

  private void Answer()
  {
    while (_requests.TryDequeue(out var request))
    {
      request.TryBegin();
      _engine.Complete(request, InputOutcome.Completed);
    }
  }
}
