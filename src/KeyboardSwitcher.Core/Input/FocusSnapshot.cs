using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Input;

/// <summary>
/// Where the text goes. After every change of the focus a snapshot with <see cref="FieldState.Unknown"/> has to come at
/// once, and the complete one when the slow questions are answered. Until then the field is the last known one of the
/// window, so that a report of the same field changes nothing. The answer can name another field of this window.
/// </summary>
/// <param name="Field">The field.</param>
/// <param name="State">Whether the program may work there.</param>
/// <param name="ProcessName">The name for the application profile, or null if it is unknown.</param>
/// <param name="Layout">The layout that is on in the window.</param>
/// <param name="IsSnippingWindow">Whether this is the window in which the user selects a screenshot (FR-67).</param>
/// <param name="Cell">The part of an Excel window that takes the text of a cell (FR-68), or null for every other window.</param>
public sealed record FocusSnapshot(
  FieldIdentity Field,
  FieldState State,
  string? ProcessName = null,
  ActiveLayout Layout = default,
  bool IsSnippingWindow = false,
  CellPlace? Cell = null)
{
  /// <summary>Nothing is known, as at the start.</summary>
  public static FocusSnapshot Unknown { get; } = new(default, FieldState.Unknown);
}
