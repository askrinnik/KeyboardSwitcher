using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.App.Texts;

namespace KeyboardSwitcher.App.Problems;

/// <summary>A problem in the words of the user.</summary>
/// <param name="Title">What happened.</param>
/// <param name="Text">What it means and what the user can do.</param>
/// <param name="Place">Where the user can solve it.</param>
/// <param name="AcceptName">The button that opens the place, or an empty text.</param>
internal sealed record ProblemMessage(string Title, string Text, ProblemPlace Place, string AcceptName)
{
  /// <summary>Returns the message of a problem. Each value of the enumeration needs one.</summary>
  public static ProblemMessage From(ProgramProblem problem, InterfaceTexts texts)
  {
    var (title, text, place) = problem switch
    {
      ProgramProblem.SettingsNotLoaded =>
        (texts.ProblemSettingsNotLoaded, texts.ProblemSettingsNotLoadedText, ProblemPlace.Settings),
      ProgramProblem.SettingsIncomplete =>
        (texts.ProblemSettingsIncomplete, texts.ProblemSettingsIncompleteText, ProblemPlace.Settings),
      ProgramProblem.SettingsNotSaved =>
        (texts.ProblemSettingsNotSaved, texts.ProblemSettingsNotSavedText, ProblemPlace.None),
      ProgramProblem.DataNotLoaded =>
        (texts.ProblemDataNotLoaded, texts.ProblemDataNotLoadedText, ProblemPlace.None),
      ProgramProblem.LayoutNotChosen =>
        (texts.ProblemLayoutNotChosen, texts.ProblemLayoutNotChosenText, ProblemPlace.Layouts),
      ProgramProblem.LayoutRemoved =>
        (texts.ProblemLayoutRemoved, texts.ProblemLayoutRemovedText, ProblemPlace.Layouts),
      ProgramProblem.RulesInConflict =>
        (texts.ProblemRulesInConflict, texts.ProblemRulesInConflictText, ProblemPlace.Rules),
      ProgramProblem.HookNotInstalled =>
        (texts.ProblemHookNotInstalled, texts.ProblemHookNotInstalledText, ProblemPlace.None),
      ProgramProblem.PuntoSwitcherRunning =>
        (texts.ProblemPuntoSwitcher, texts.ProblemPuntoSwitcherText, ProblemPlace.StartupPage),
      _ => throw new ArgumentOutOfRangeException(nameof(problem), problem, "The problem has no message."),
    };
    var accept = place switch
    {
      ProblemPlace.Settings => texts.ProblemOpenSettings,
      ProblemPlace.Layouts => texts.ProblemOpenLayouts,
      ProblemPlace.Rules => texts.ProblemOpenRules,
      ProblemPlace.StartupPage => texts.AutostartOpenPage,
      _ => "",
    };
    return new(title, text, place, accept);
  }
}
