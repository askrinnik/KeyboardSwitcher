using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>Shows <see cref="DiagnosticsSection"/>.</summary>
internal sealed partial class DiagnosticsView : UserControl
{
  public DiagnosticsView() => InitializeComponent();

  private DiagnosticsSection? Section => DataContext as DiagnosticsSection;

  private void OnAddressKeyDown(object sender, KeyEventArgs e)
  {
    if (e.Key == Key.Enter)
    {
      e.Handled = true;
      Section?.FinishAddress();
    }
    else if (e.Key == Key.Escape && Section is { IsAddressChanged: true } section)
    {
      e.Handled = true;
      section.RestoreAddress.Execute(null);
    }
  }

  /// <summary>Not when the whole window loses the keyboard: the user can come back and go on with the address.</summary>
  private void OnAddressLostFocus(object sender, RoutedEventArgs e) => Section?.FinishAddress();

  /// <summary>The button is gone after its command, which comes after this event. The keyboard must have a place then.</summary>
  private void OnRestoreClick(object sender, RoutedEventArgs e) => AddressBox.Focus();
}
