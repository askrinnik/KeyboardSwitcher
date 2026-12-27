using System.Windows;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>Shows <see cref="ProgramsSection"/>.</summary>
internal sealed partial class ProgramsView : ListWithDetailsView
{
  public ProgramsView()
  {
    InitializeComponent();
    DataContextChanged += (_, e) => (e.NewValue as ProgramsSection)?.FocusWanted = MoveFocusTo;
  }

  private void MoveFocusTo(ProgramPart part)
  {
    var row = ShowSelectedRow(ProgramList);
    UIElement? target = part switch
    {
      ProgramPart.NewName => NewNameField.NameBox,
      ProgramPart.Mode => ModeBox,
      _ => row,
    };
    (target ?? ProgramList).Focus();
    if (part == ProgramPart.NewName)
    {
      // In a small window the page has scrolled to the row, and a field that already has the keyboard does not come back.
      NewNameMessage.BringIntoView();
      NewNameField.BringIntoView();
    }
  }
}
