using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>Shows <see cref="RulesSection"/>.</summary>
internal sealed partial class RulesView : UserControl
{
  public RulesView()
  {
    InitializeComponent();
    DataContextChanged += (_, e) => (e.NewValue as RulesSection)?.FocusWanted = MoveFocusTo;
  }

  private RulesSection? Section => DataContext as RulesSection;

  private void MoveFocusTo(RulePart part)
  {
    if (part == RulePart.Word)
    {
      // The field appears with a new rule.
      UpdateLayout();
      WordBox.Focus();
      WordBox.SelectAll();
      return;
    }

    // The change can have moved or replaced the row, and only an existing one can get the focus.
    UpdateLayout();
    if (RuleList.SelectedItem is { } selected)
    {
      RuleList.ScrollIntoView(selected);
      UpdateLayout();
    }

    var row = RuleList.SelectedItem is null
      ? null
      : RuleList.ItemContainerGenerator.ContainerFromItem(RuleList.SelectedItem) as ListBoxItem;
    ((UIElement?)row ?? (Section is { HasRules: true, HasEntries: false } ? SearchBox : NewButton)).Focus();
  }

  private void OnWordKeyDown(object sender, KeyEventArgs e)
  {
    if (e.Key == Key.Enter)
    {
      e.Handled = true;
      if (Section is { IsNew: true } section)
      {
        section.Add.Execute(null);
      }
      else
      {
        Section?.FinishWord();
      }
    }
    else if (e.Key == Key.Escape && Section is { CanDiscard: true } changed)
    {
      e.Handled = true;
      changed.Discard.Execute(null);
    }
  }

  /// <summary>Not when the whole window loses the keyboard: the user can come back and go on with the word.</summary>
  private void OnWordLostFocus(object sender, RoutedEventArgs e) => Section?.FinishWord();

  private void OnListMouseWheel(object sender, MouseWheelEventArgs e) => ListWheel.PassOnAtTheEnd((ListBox)sender, e);
}
