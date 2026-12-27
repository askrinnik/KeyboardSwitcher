using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>Shows <see cref="ProgramsSection"/>.</summary>
internal sealed partial class ProgramsView : UserControl
{
  public ProgramsView()
  {
    InitializeComponent();
    DataContextChanged += (_, e) => (e.NewValue as ProgramsSection)?.FocusWanted = MoveFocusTo;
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
    if (part == ProgramPart.NewName)
    {
      // In a small window the page has scrolled to the row, and a field that already has the keyboard does not come back.
      NewNameMessage.BringIntoView();
      NewNameBox.BringIntoView();
    }
  }

  /// <summary>The settings of another program begin with its name.</summary>
  private void OnProgramChanged(object sender, SelectionChangedEventArgs e) => DetailsScroll.ScrollToTop();

  private void OnDetailsMouseWheel(object sender, MouseWheelEventArgs e) => ListWheel.PassOnAtTheEnd(DetailsScroll, e);

  private void OnListMouseWheel(object sender, MouseWheelEventArgs e) => ListWheel.PassOnAtTheEnd((ListBox)sender, e);
}
