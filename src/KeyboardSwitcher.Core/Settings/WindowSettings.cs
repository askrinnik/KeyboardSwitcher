namespace KeyboardSwitcher.Core.Settings;

/// <summary>
/// The size of the settings window (FR-85), in units of 1/96 inch and without the factor for larger texts. So it fits each
/// monitor. The position is not remembered, because its monitor can be gone.
/// </summary>
public sealed record WindowSettings
{
  /// <summary>Below it the texts wrap so often that nobody can read them.</summary>
  public const int MinWidth = 480;

  /// <inheritdoc cref="MinWidth"/>
  public const int MinHeight = 360;

  /// <summary>More than any monitor has. A larger value in the file is an error.</summary>
  public const int MaxLength = 20_000;

  /// <summary>The size on the first start.</summary>
  public static WindowSettings Default { get; } = new();

  /// <summary>
  /// Wide enough for the sections with two columns, and not wider than a monitor with 1920 pixels at 200%. The height also
  /// fits on a monitor with 768 pixels at 100%.
  /// </summary>
  public int Width { get; init; } = 960;

  /// <inheritdoc cref="Width"/>
  public int Height { get; init; } = 680;

  /// <summary>Whether the window fills the monitor. The size is then the one after "Restore".</summary>
  public bool IsMaximized { get; init; }
}
