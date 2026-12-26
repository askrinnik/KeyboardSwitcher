using System.Windows;
using System.Windows.Controls;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>Shows <see cref="SoundField"/>.</summary>
internal sealed partial class SoundFieldView : UserControl
{
  public SoundFieldView() => InitializeComponent();

  /// <summary>The button is gone after its command, which comes after this event. The keyboard must have a place then.</summary>
  private void OnResetClick(object sender, RoutedEventArgs e) => TryButton.Focus();
}
