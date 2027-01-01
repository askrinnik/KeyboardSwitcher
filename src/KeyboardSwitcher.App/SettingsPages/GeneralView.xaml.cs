using System.Windows.Controls;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>Shows <see cref="GeneralSection"/>.</summary>
internal sealed partial class GeneralView : UserControl
{
  /// <summary>Large enough for a scaling of more than 200%. WPF makes it smaller, which looks better than larger.</summary>
  private const int IconPixels = 128;

  public GeneralView()
  {
    InitializeComponent();
    ProgramIcon.Source = WindowIcon.LoadSize(IconPixels);
  }
}
