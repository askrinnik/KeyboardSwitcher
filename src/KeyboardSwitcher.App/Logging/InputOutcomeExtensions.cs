using KeyboardSwitcher.Core.Correction;

namespace KeyboardSwitcher.App.Logging;

internal static class InputOutcomeExtensions
{
  /// <summary>
  /// Whether something did not work. An empty selection, a changed focus or a held key are normal and end a correction
  /// as intended.
  /// </summary>
  public static bool IsProblem(this InputOutcome outcome) => outcome
    is InputOutcome.LayoutNotChanged
    or InputOutcome.ClipboardBusy
    or InputOutcome.InputBlocked
    or InputOutcome.Failed
    or InputOutcome.TimedOut;
}
