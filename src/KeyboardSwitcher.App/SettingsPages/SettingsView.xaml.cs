using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>
/// The content of the settings window: the list of the sections, the selected one, and a message if the settings are not
/// saved. It is apart from the window, so that tests can draw it without showing a window.
/// </summary>
internal sealed partial class SettingsView : UserControl
{
  public SettingsView(SettingsModel model)
  {
    DataContext = model;
    InitializeComponent();
  }

  /// <summary>
  /// Makes everything larger, see <see cref="Windows.Shell.TextScale"/>. The theme has fixed sizes for its texts, and
  /// larger texts alone would not fit into its controls.
  /// </summary>
  public void SetTextScale(double scale) =>
    Page.LayoutTransform = scale == 1 ? Transform.Identity : new ScaleTransform(scale, scale);

  /// <summary>Gives the keyboard to the list, so that the arrow keys and Tab work at once.</summary>
  public void FocusList()
  {
    SectionList.Focus();
    SectionList.MoveFocus(new(FocusNavigationDirection.First));
  }

  /// <summary>Gives the keyboard to the row of the selected section.</summary>
  public void FocusSection() =>
    (SectionList.ItemContainerGenerator.ContainerFromItem(SectionList.SelectedItem) as ListBoxItem)?.Focus();

  /// <summary>Tells the section the height that is left below the title, see <see cref="ListWithDetails"/>.</summary>
  private void OnPageSizeChanged(object sender, SizeChangedEventArgs e) => ListWithDetails.SetRoom(
    SectionContent,
    PageScroll.ActualHeight
      - PageContent.Margin.Top - PageContent.Margin.Bottom
      - PageTitle.ActualHeight - PageTitle.Margin.Bottom);

  /// <summary>Not only the arrow keys change the section, and with large texts the list is higher than the window.</summary>
  private void OnSectionChanged(object sender, SelectionChangedEventArgs e)
  {
    // The list boxes of the sections send the same event through this view.
    if (e.OriginalSource == SectionList && SectionList.SelectedItem is { } selected)
    {
      SectionList.ScrollIntoView(selected);
    }
  }
}
