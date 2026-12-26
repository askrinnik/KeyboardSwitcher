namespace KeyboardSwitcher.Core.Correction;

/// <summary>How an <see cref="InputRequest"/> ended, also for the metric <c>replacement.failures</c>.</summary>
public enum InputOutcome
{
  /// <summary>Everything is done, and the change of the layout is confirmed.</summary>
  Completed,

  /// <summary>The text is replaced, but the layout is still the old one. The text stays.</summary>
  LayoutNotChanged,

  /// <summary>Nothing is selected, or the selected object has no text, so nothing changed (FR-35).</summary>
  NothingSelected,

  /// <summary>Another program has the clipboard, so nothing changed.</summary>
  ClipboardBusy,

  /// <summary>
  /// Another field has the focus (NFR-4). Nothing was sent, unless the application needs a pause after the Backspaces and
  /// the focus moved in it: then the old text is deleted and the new one is missing.
  /// </summary>
  FocusChanged,

  /// <summary>Ctrl, Alt or Win is down unexpectedly. Nothing was sent.</summary>
  ModifierHeld,

  /// <summary>
  /// Windows did not accept the input, or only the first part of it, so the boundary key was not typed. The text on the
  /// screen is unknown.
  /// </summary>
  InputBlocked,

  /// <summary>An error in the worker before the boundary key was typed.</summary>
  Failed,

  /// <summary>The time limit is over (NFR-6). Only the engine sets it.</summary>
  TimedOut,

  /// <summary>A click or a change of the focus came first. Only the engine sets it.</summary>
  Interrupted,
}
