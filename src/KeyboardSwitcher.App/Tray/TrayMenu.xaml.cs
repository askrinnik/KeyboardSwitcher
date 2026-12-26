using System.Windows;
using System.Windows.Controls;

namespace KeyboardSwitcher.App.Tray;

/// <summary>The menu of the tray icon (FR-75). WPF gives it the keyboard and the names for a screen reader.</summary>
internal sealed partial class TrayMenu : ContextMenu
{
  private readonly TrayMenuModel _model;

  public TrayMenu(TrayMenuModel model)
  {
    _model = model;
    DataContext = model;
    InitializeComponent();
  }

  private void OnOfferClick(object sender, RoutedEventArgs e) => _model.Offer?.Accept.Execute(null);

  private void OnSettingsClick(object sender, RoutedEventArgs e) => _model.OpenSettings();

  private void OnExitClick(object sender, RoutedEventArgs e) => _model.Exit();
}
