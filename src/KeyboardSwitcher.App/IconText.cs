using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;

namespace KeyboardSwitcher.App;

/// <summary>
/// An icon of <see cref="InterfaceIcons"/>. It has the colour of the texts around it. It always stands next to a name, so a
/// screen reader does not see it.
/// </summary>
internal sealed class IconText : TextBlock
{
  /// <summary>Both are parts of Windows. Only Windows 11 has the first one.</summary>
  internal static readonly FontFamily Font = new("Segoe Fluent Icons, Segoe MDL2 Assets");

  public IconText()
  {
    FontFamily = Font;
    FontSize = 16;
  }

  protected override AutomationPeer? OnCreateAutomationPeer() => null;
}
