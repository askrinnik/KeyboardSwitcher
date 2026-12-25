namespace KeyboardSwitcher.Core.Layouts;

/// <summary>
/// The layout that is on in the focused window. The default value is a layout about which nothing is known; it counts as
/// a foreign one.
/// </summary>
public readonly record struct ActiveLayout
{
  /// <summary>The language if one of the working layouts is on, or null for a foreign layout (FR-5).</summary>
  public Language? Language { get; private init; }

  /// <summary>The characters of a foreign layout, or null if they are not known.</summary>
  public KeyboardLayout? ForeignKeys { get; private init; }

  /// <summary>One of the two working layouts.</summary>
  public static ActiveLayout Working(Language language) => new() { Language = language };

  /// <summary>Another layout. Without its characters the text on the screen is unknown, and it cannot be converted.</summary>
  public static ActiveLayout Foreign(KeyboardLayout? keys) => new() { ForeignKeys = keys };
}
