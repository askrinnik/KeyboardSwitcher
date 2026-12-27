using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>
/// The mouse wheel over a list or another scrolled part in a page that also scrolls. At its end the part gives the wheel to
/// the page. Otherwise the page would stand still as soon as the mouse comes over the part.
/// </summary>
internal static class ListWheel
{
  /// <summary>The answer of a list to its event PreviewMouseWheel.</summary>
  public static void PassOnAtTheEnd(ListBox list, MouseWheelEventArgs e)
  {
    if (FindScrollViewer(list) is { } viewer
      && VisualTreeHelper.GetParent(list) is UIElement parent)
    {
      PassOnAtTheEnd(viewer, parent, e);
    }
  }

  /// <summary>
  /// The answer of the content of a <see cref="ScrollViewer"/> to its event MouseWheel. Not to the one with the preview,
  /// because the content can have an open drop-down list, which needs the wheel first.
  /// </summary>
  public static void PassOnAtTheEnd(ScrollViewer viewer, MouseWheelEventArgs e)
  {
    if (VisualTreeHelper.GetParent(viewer) is UIElement parent)
    {
      PassOnAtTheEnd(viewer, parent, e);
    }
  }

  private static void PassOnAtTheEnd(ScrollViewer viewer, UIElement parent, MouseWheelEventArgs e)
  {
    if (e.Delta > 0 ? viewer.VerticalOffset <= 0 : viewer.VerticalOffset >= viewer.ScrollableHeight)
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
