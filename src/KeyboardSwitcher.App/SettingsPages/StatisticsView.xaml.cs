using System.Windows;
using System.Windows.Controls;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>Shows <see cref="StatisticsSection"/>.</summary>
internal sealed partial class StatisticsView : UserControl
{
  public StatisticsView() => InitializeComponent();

  /// <summary>The two buttons disappear after their command, which comes after this event. The keyboard must have a place then.</summary>
  private void OnConfirmClick(object sender, RoutedEventArgs e) => CollectionBox.Focus();

  /// <inheritdoc cref="OnConfirmClick"/>
  private void OnCancelClick(object sender, RoutedEventArgs e) => DeleteButton.Focus();
}
