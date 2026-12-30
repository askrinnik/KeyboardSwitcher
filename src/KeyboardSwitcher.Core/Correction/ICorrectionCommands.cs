using KeyboardSwitcher.Core.Input;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>
/// What the engine asks other threads to do. The methods are called on the input thread, also inside the keyboard hook,
/// so they only pass the work on. The commands carry typed text and must not be logged.
/// </summary>
/// <remarks>
/// <see cref="Replace"/>, <see cref="ConvertSelection"/> and <see cref="Replay"/> never call the engine back directly. The
/// worker posts the result to the input thread, which calls <see cref="CorrectionEngine.Complete"/>. The engine waits for
/// one request at a time.
/// </remarks>
public interface ICorrectionCommands
{
  /// <summary>Replaces text and switches the layout.</summary>
  public void Replace(ReplacementRequest request);

  /// <summary>Converts the selected text.</summary>
  public void ConvertSelection(SelectionRequest request);

  /// <summary>
  /// Sends held keys. The result is <see cref="InputOutcome.Completed"/> as soon as Windows has accepted them.
  /// </summary>
  public void Replay(ReplayRequest request);

  /// <summary>
  /// Sends held keys on the calling thread and returns when Windows has accepted them. The worker did not answer, so
  /// this must not wait for it (NFR-6). It is the only command that sends input inside the keyboard hook. The hook may be
  /// called again meanwhile; the engine is ready for that.
  /// </summary>
  public void Release(ReadOnlyMemory<KeyEvent> keys);

  /// <summary>
  /// Asks what stands before the cursor, because the user deleted text that the engine does not know (FR-60). The answer
  /// goes to <see cref="CorrectionEngine.LearnCursorPlace"/>. It may be late or never come.
  /// </summary>
  /// <param name="question">The number of the question. Only the newest one counts.</param>
  public void AskAboutCursor(long question);

  /// <summary>Offers a rule for a word whose correction the user took back twice (FR-54).</summary>
  public void OfferRule(RuleOffer offer);
}
