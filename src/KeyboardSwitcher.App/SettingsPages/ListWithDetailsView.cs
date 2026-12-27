using System.Windows.Controls;
using System.Windows.Input;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>
/// A section whose content is <see cref="ListWithDetails"/>, with a <see cref="ScrollViewer"/> as the details. The XAML of
/// the section connects the events of its lists and of its details with the methods here.
/// </summary>
internal abstract class ListWithDetailsView : UserControl
{
  private object? _shown;

  private ScrollViewer Details => (ScrollViewer)((ListWithDetails)Content).Details;

  /// <summary>Scrolls a list to its selected row.</summary>
  /// <returns>The row, which can get the keyboard, or null if none is selected.</returns>
  protected ListBoxItem? ShowSelectedRow(ListBox list)
  {
    // The change can have moved or replaced the row, and only an existing one can get the focus.
    UpdateLayout();
    if (list.SelectedItem is not { } selected)
    {
      return null;
    }

    list.ScrollIntoView(selected);
    UpdateLayout();
    return list.ItemContainerGenerator.ContainerFromItem(selected) as ListBoxItem;
  }

  protected void ScrollDetailsToTop() => Details.ScrollToTop();

  /// <summary>The details of another row begin with its name.</summary>
  protected void OnRowChanged(object sender, SelectionChangedEventArgs e)
  {
    // A row that moves in the list loses its selection for a moment. The user can be in the middle of its details then.
    if (((ListBox)sender).SelectedItem is { } selected && selected != _shown)
    {
      _shown = selected;
      ScrollDetailsToTop();
    }
  }

  protected void OnDetailsMouseWheel(object sender, MouseWheelEventArgs e) => ListWheel.PassOnAtTheEnd(Details, e);

  protected void OnListMouseWheel(object sender, MouseWheelEventArgs e) => ListWheel.PassOnAtTheEnd((ListBox)sender, e);
}
