using KeyboardSwitcher.Core.Input;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>
/// What happened, for sounds, log, metrics, statistics and the tray icon. Nothing here contains text, key codes or the
/// length of a word (TEL-4). The methods are called on the input thread, also inside the keyboard hook, so they only
/// count or pass the event on, and they do not call the engine.
/// </summary>
public interface ICorrectionEvents
{
  /// <summary>A word was evaluated.</summary>
  public void OnDecision(DecisionReport report);

  /// <summary>A correction ended, successfully or not.</summary>
  public void OnCorrection(CorrectionReport report);

  /// <summary>The buffer forgot something.</summary>
  public void OnBufferReset(BufferResetReason reason);

  /// <summary>Automatic correction became effective or not, or the reasons changed (FR-71).</summary>
  public void OnObstaclesChanged(AutoCorrectionObstacles obstacles);
}
