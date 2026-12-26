using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Windows.Layouts;

/// <summary>The layout that was on in a window at one moment.</summary>
/// <param name="Active">The layout for <see cref="CorrectionEngine.ChangeLayout"/>. It is the default value if nothing is known.</param>
/// <param name="Installed">The entry in the keyboard list, for the icon (FR-70), or null if it is unknown.</param>
/// <param name="ObservedAt">The timestamp directly before the reading, for the same method of the engine.</param>
/// <param name="IsRefreshNeeded">
/// Whether the window has a layout that <see cref="LayoutReader.Refresh"/> has not read yet, for example a new one. Read
/// again after the refresh.
/// </param>
public readonly record struct LayoutReading(
  ActiveLayout Active, InstalledLayout? Installed, long ObservedAt, bool IsRefreshNeeded);
