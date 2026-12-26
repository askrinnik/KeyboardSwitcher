using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>An item in the list of the layouts.</summary>
/// <param name="Id">The layout.</param>
/// <param name="Name">The name of Windows, with a remark if the layout is not installed.</param>
internal sealed record LayoutChoice(LayoutId Id, string Name)
{
  /// <summary>A screen reader uses it as the name of the item.</summary>
  public override string ToString() => Name;
}
