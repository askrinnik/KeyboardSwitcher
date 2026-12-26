using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Layouts;

namespace KeyboardSwitcher.App.Running;

/// <summary>Everything that the interface shows, as one immutable snapshot (NFR-3).</summary>
/// <param name="Settings">The settings that apply now.</param>
/// <param name="Layouts">The installed layouts and the two working ones, for the settings window.</param>
/// <param name="ActiveLayout">
/// The layout of the active window for the icon (FR-70). It is null until the first window is known. While no window is
/// active, it is the last one.
/// </param>
/// <param name="Obstacles">Why automatic correction does nothing now, for the grey icon and its tooltip (FR-71, FR-72).</param>
/// <param name="IsHookInstalled">Whether the program gets the keys. Without that nothing works, also not the hotkeys.</param>
public sealed record ProgramState(
  AppSettings Settings,
  LayoutSnapshot Layouts,
  InstalledLayout? ActiveLayout,
  AutoCorrectionObstacles Obstacles,
  bool IsHookInstalled)
{
  /// <summary>Hides the content: the rules have words of the user (SEC-3).</summary>
  public override string ToString() => nameof(ProgramState);
}
