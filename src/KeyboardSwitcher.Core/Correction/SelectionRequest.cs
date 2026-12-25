using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>
/// Converts the selected text (FR-33). Copying changes no text, so <see cref="InputRequest.TryBegin"/> belongs directly
/// before the new text is pasted.
/// </summary>
public sealed class SelectionRequest : InputRequest
{
  internal SelectionRequest()
  {
  }

  /// <summary>The field that must still have the focus (NFR-4).</summary>
  public required FieldIdentity Field { get; init; }

  /// <summary>The working layouts for the conversion.</summary>
  public required WorkingLayouts Layouts { get; init; }

  /// <summary>The layout that is on, or null for a foreign one. It decides if the letters of the text do not.</summary>
  public required Language? ActiveLayout { get; init; }

  /// <summary>The modifiers of the hotkey, which are still down.</summary>
  public HotkeyModifiers HeldModifiers { get; init; }

  /// <summary>The technical options of the application (FR-43).</summary>
  public required ApplicationBehavior Behavior { get; init; }
}
