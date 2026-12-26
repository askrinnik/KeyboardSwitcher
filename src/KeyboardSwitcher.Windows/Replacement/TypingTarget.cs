using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Windows.Replacement;

/// <summary>Checks directly before every input that it goes to the right place.</summary>
/// <param name="system">Windows.</param>
/// <param name="getFocus">Returns the current focus on any thread.</param>
internal sealed class TypingTarget(IReplacementSystem system, Func<FocusSnapshot> getFocus)
{
  /// <summary>Looks for a reason not to type (NFR-4). Shift is never a reason.</summary>
  /// <param name="field">The field of the request.</param>
  /// <param name="heldModifiers">The modifiers that the user is known to hold.</param>
  internal InputOutcome? FindObstacle(FieldIdentity field, HotkeyModifiers heldModifiers)
  {
    // The snapshot knows the field inside the window and passwords, but it can be some milliseconds old.
    var focus = getFocus();
    if (focus.Field != field || focus.State != FieldState.Text || system.FindFocusedWindow() != (nint)field.Window)
    {
      return InputOutcome.FocusChanged;
    }

    var unexpected = ModifierKeys.Read(system).Kinds & ~(heldModifiers | HotkeyModifiers.Shift);
    return unexpected != HotkeyModifiers.None ? InputOutcome.ModifierHeld : null;
  }
}
