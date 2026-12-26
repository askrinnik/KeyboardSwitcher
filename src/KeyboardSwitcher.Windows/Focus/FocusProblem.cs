namespace KeyboardSwitcher.Windows.Focus;

/// <summary>A failure of the focus thread, for the log.</summary>
public enum FocusProblem
{
  /// <summary>An error while the focus was checked. The field counts as unknown until the next check.</summary>
  CheckFailed,

  /// <summary>Windows does not report changes of the focus. They are only noticed by the regular check.</summary>
  EventsUnavailable,

  /// <summary>UI Automation cannot be used, so only the window style tells about password fields.</summary>
  AutomationUnavailable,
}
