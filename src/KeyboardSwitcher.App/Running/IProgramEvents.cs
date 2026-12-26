using KeyboardSwitcher.Core.Correction;

namespace KeyboardSwitcher.App.Running;

/// <summary>What the interface has to know: the icon, the sounds, the messages and the settings window.</summary>
/// <remarks>
/// The methods are called one after another on a thread of the thread pool, never on the input thread and never on the
/// thread of the windows. So they may be slow, but a window has to be changed on its own thread. An error in them is
/// logged, and the program goes on.
/// </remarks>
public interface IProgramEvents
{
  /// <summary>Something in the state changed: the layout, the obstacles, the settings (FR-70, FR-71).</summary>
  /// <param name="state">The state after the change. <see cref="SwitcherProgram.State"/> can be newer already.</param>
  public void OnStateChanged(ProgramState state);

  /// <summary>A correction ended. Its kind and <see cref="CorrectionReport.IsTextChanged"/> decide about the sound (FR-90, FR-94).</summary>
  public void OnCorrection(CorrectionReport report);

  /// <summary>The user took a correction back twice (FR-54). Without a consent the word must not be stored.</summary>
  public void OnRuleOffered(RuleOffer offer);

  /// <summary>Something that the user should be told. It comes again only after <see cref="OnProblemSolved"/>.</summary>
  public void OnProblem(ProgramProblem problem);

  /// <summary>A problem does not exist any more.</summary>
  public void OnProblemSolved(ProgramProblem problem);

  /// <summary>
  /// The user started the program again, so the settings window has to come to the front (FR-100). It comes only after
  /// the first <see cref="OnStateChanged"/>, so the settings are known.
  /// </summary>
  public void OnSettingsRequested();
}
