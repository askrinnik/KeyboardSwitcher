using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>Shows <see cref="ProgramsSection"/>.</summary>
internal sealed partial class ProgramsView : UserControl
{
  public ProgramsView()
  {
    InitializeComponent();
    DataContextChanged += (_, e) => (e.NewValue as ProgramsSection)?.FocusWanted = MoveFocusTo;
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

  private void MoveFocusTo(ProgramPart part)
  {
    // The change can have moved or replaced the row, and only an existing one can get the focus.
    UpdateLayout();
    ProgramList.ScrollIntoView(ProgramList.SelectedItem);
    UpdateLayout();
    UIElement? target = part switch
    {
      ProgramPart.NewName => NewNameBox,
      ProgramPart.Mode => ModeBox,
      _ => ProgramList.ItemContainerGenerator.ContainerFromItem(ProgramList.SelectedItem) as ListBoxItem,
    };
    (target ?? ProgramList).Focus();
  }

  /// <summary>
  /// At its end a list gives the mouse wheel to the page. Otherwise the page would stand still as soon as the mouse comes
  /// over the list.
  /// </summary>
  private void OnListMouseWheel(object sender, MouseWheelEventArgs e)
  {
    var list = (ListBox)sender;
    if (FindScrollViewer(list) is { } viewer
      && VisualTreeHelper.GetParent(list) is UIElement parent
      && (e.Delta > 0 ? viewer.VerticalOffset <= 0 : viewer.VerticalOffset >= viewer.ScrollableHeight))
    {
      e.Handled = true;
      parent.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent });
    }
  }
}
