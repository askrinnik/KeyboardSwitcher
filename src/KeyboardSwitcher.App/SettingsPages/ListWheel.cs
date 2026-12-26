using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>
/// The mouse wheel over a list in a page that also scrolls. At its end the list gives the wheel to the page. Otherwise the
/// page would stand still as soon as the mouse comes over the list.
/// </summary>
internal static class ListWheel
{
  /// <summary>The answer of a list to its event PreviewMouseWheel.</summary>
  public static void PassOnAtTheEnd(ListBox list, MouseWheelEventArgs e)
  {
    if (FindScrollViewer(list) is { } viewer
      && VisualTreeHelper.GetParent(list) is UIElement parent
      && (e.Delta > 0 ? viewer.VerticalOffset <= 0 : viewer.VerticalOffset >= viewer.ScrollableHeight))
    {
      e.Handled = true;
      parent.RaiseEvent(
        new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent });
    }
  }

  private static ScrollViewer? FindScrollViewer(DependencyObject parent)
  {
    for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
    {
      var child = VisualTreeHelper.GetChild(parent, index);
      if ((child as ScrollViewer ?? FindScrollViewer(child)) is { } found)
      {
        return found;
      }
    }

    return null;
  }
}
