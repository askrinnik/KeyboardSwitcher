namespace KeyboardSwitcher.App;

/// <summary>
/// The icon of each thing in the interface, so that a thing has the same icon everywhere. They are characters of the fonts
/// in <see cref="IconText"/>, and both fonts must have them.
/// </summary>
internal static class InterfaceIcons
{
  /// <summary>Sliders. The gear stands for all settings together.</summary>
  public const string General = "\uE9E9";

  /// <summary>A globe, as Windows shows its languages.</summary>
  public const string Layouts = "\uE774";

  /// <summary>A keyboard.</summary>
  public const string Hotkeys = "\uE765";

  /// <summary>Tiles, as in the start menu.</summary>
  public const string Programs = "\uE74C";

  /// <summary>A list with check marks.</summary>
  public const string Rules = "\uE9D5";

  /// <summary>A loudspeaker.</summary>
  public const string Sounds = "\uE767";

  /// <summary>An area below a curve, as in a chart.</summary>
  public const string Statistics = "\uE9D2";

  /// <summary>A curve of measured values.</summary>
  public const string Diagnostics = "\uE9D9";

  /// <summary>A triangle with an exclamation mark: a message that needs attention.</summary>
  public const string Warning = "\uE7BA";

  /// <summary>
  /// Letters of two scripts. The keyboard already stands for the hotkeys, and an icon with a check mark in it would look
  /// like a state.
  /// </summary>
  public const string AutoCorrection = "\uE8C1";

  /// <summary>A gear, as for the settings of Windows.</summary>
  public const string Settings = "\uE713";

  /// <summary>A door. The power sign could also mean the computer.</summary>
  public const string Exit = "\uF3B1";
}
