using System.Collections.Concurrent;
using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.Core.Correction;

namespace KeyboardSwitcher.App.Tests.Running;

/// <summary>Records what the interface would show.</summary>
internal sealed class InterfaceRecorder : IProgramEvents
{
  public ConcurrentQueue<ProgramState> States { get; } = [];

  public ConcurrentQueue<CorrectionReport> Corrections { get; } = [];

  public ConcurrentQueue<RuleOffer> Offers { get; } = [];

  public ConcurrentQueue<ProgramProblem> Problems { get; } = [];

  public ConcurrentQueue<ProgramProblem> Solved { get; } = [];

  /// <summary>For each request to open the settings, whether the settings were known.</summary>
  public ConcurrentQueue<bool> SettingsRequests { get; } = [];

  /// <summary>Called at every correction, for example to simulate an error.</summary>
  public Action OnReport { get; set; } = () => { };

  public void OnStateChanged(ProgramState state) => States.Enqueue(state);

  public void OnCorrection(CorrectionReport report)
  {
    Corrections.Enqueue(report);
    OnReport();
  }

  public void OnRuleOffered(RuleOffer offer) => Offers.Enqueue(offer);

  public void OnProblem(ProgramProblem problem) => Problems.Enqueue(problem);

  public void OnProblemSolved(ProgramProblem problem) => Solved.Enqueue(problem);

  public void OnSettingsRequested() => SettingsRequests.Enqueue(!States.IsEmpty);
}
