namespace KeyboardSwitcher.Core.Correction;

/// <summary>
/// Why automatic correction does nothing now, for the icon and its tooltip (FR-71, FR-72). Several reasons can apply at
/// once. A field that is still being checked is not a reason, because the icon would flicker at every change of the focus.
/// </summary>
[Flags]
public enum AutoCorrectionObstacles
{
  /// <summary>Automatic correction is effective.</summary>
  None = 0,

  /// <summary>The user turned it off (FR-76).</summary>
  TurnedOff = 1,

  /// <summary>A foreign layout is on (FR-5).</summary>
  ForeignLayout = 2,

  /// <summary>The mode of the application is "only manually" or "off".</summary>
  ApplicationMode = 4,

  /// <summary>A window of an administrator has the focus.</summary>
  ElevatedWindow = 8,

  /// <summary>A working layout is not installed or not chosen (FR-6).</summary>
  MissingLayout = 16,

  /// <summary>The data files are missing or damaged.</summary>
  MissingData = 32,

  /// <summary>A password field has the focus (SEC-4). The PRD does not list it for the icon, so the interface decides.</summary>
  PasswordField = 64,
}
