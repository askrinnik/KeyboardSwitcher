using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Windows.Layouts;

/// <summary>What Windows knows about layouts. Tests replace it to get layouts that the computer does not have.</summary>
internal interface ILayoutSystem
{
  /// <summary>Returns the handles of the installed layouts, or nothing if Windows gives no answer.</summary>
  public IReadOnlyList<nint> GetInstalled();

  /// <summary>Returns the name that is the same after a restart, or null if Windows has no such layout.</summary>
  public LayoutId? FindId(nint handle);

  /// <summary>Returns the name for the user.</summary>
  public string GetDisplayName(LayoutId id);

  /// <summary>
  /// Returns the layout that is on in a window, or zero if that is unknown. Without a window it takes the one that gets
  /// the keys.
  /// </summary>
  public nint GetActive(nint window);

  /// <summary>
  /// Translates a key without a change of the keyboard state. The keypad acts as with Num Lock on.
  /// </summary>
  /// <returns>The number of UTF-16 units, zero without a character, or a negative number for a dead key.</returns>
  public int Translate(nint handle, KeyStroke stroke, Span<char> buffer);
}
