using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.Core.Settings;

/// <summary>How the program behaves in one application: the mode and the technical options.</summary>
public sealed record ApplicationBehavior
{
  /// <summary>
  /// The longest <see cref="TextDelayMilliseconds"/>. A replacement ends after 500 ms (NFR-6) and also needs time to
  /// change the layout.
  /// </summary>
  public const int MaxTextDelayMilliseconds = 200;

  /// <summary>The behaviour in every application without a profile (FR-41).</summary>
  public static ApplicationBehavior Standard { get; } = new();

  /// <summary>How much the program corrects by itself here.</summary>
  public ApplicationMode Mode { get; init; } = ApplicationMode.Normal;

  /// <summary>Whether Enter runs a command here, so that a word is not corrected by it (FR-15).</summary>
  public bool IsTerminal { get; init; }

  /// <summary>
  /// Whether the hotkey for the selected text works here. In a terminal it is off by default: the conversion sends
  /// Ctrl+C, and without a selection this interrupts the running command (FR-33).
  /// </summary>
  public bool IsSelectionHotkeyOn { get; init; } = true;

  /// <summary>How the new text is sent to the application (FR-43).</summary>
  public TextInputMethod TextInput { get; init; } = TextInputMethod.Unicode;

  /// <summary>
  /// The pause between the Backspaces and the new text. Zero sends both in one step, so no other key can come between.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative or too long.</exception>
  public int TextDelayMilliseconds
  {
    get;
    init => field = SettingRange.Check(value, 0, MaxTextDelayMilliseconds);
  }

  /// <summary>How the layout of the application is changed (FR-43).</summary>
  public LayoutSwitchMethod LayoutSwitch { get; init; } = LayoutSwitchMethod.Request;
}
